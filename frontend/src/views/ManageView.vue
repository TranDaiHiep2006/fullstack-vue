<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div>
        <h1 class="page-title">Quản lý đầu sách</h1>
        <div class="meta">Thêm/sửa đầu sách, ngừng hiển thị, quản lý bản sao vật lý</div>
      </div>
      <div class="d-flex ga-2 flex-wrap">
        <v-btn variant="outlined" prepend-icon="mdi-file-excel-outline" to="/staff/import">Nhập Excel</v-btn>
        <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreate">Thêm đầu sách</v-btn>
      </div>
    </div>

    <v-alert v-if="msg" type="success" variant="tonal" class="mb-4">{{ msg }}</v-alert>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>

    <v-card elevation="0" class="pa-4 mb-4">
      <v-row dense>
        <v-col cols="12" md="6">
          <v-text-field v-model="q.keyword" label="Tìm tên sách / ISBN" prepend-inner-icon="mdi-magnify" clearable @update:model-value="debounced" />
        </v-col>
        <v-col cols="6" md="3">
          <v-select v-model="q.categoryId" :items="cats" item-title="Name" item-value="Id" label="Danh mục" clearable @update:model-value="load" />
        </v-col>
        <v-col cols="6" md="3">
          <v-select v-model="q.availability" :items="availItems" label="Tình trạng" clearable @update:model-value="load" />
        </v-col>
      </v-row>
    </v-card>

    <v-card elevation="0">
      <div class="overflow-x-auto"><v-table density="compact">
        <thead>
          <tr>
            <th style="width:44%">Đầu sách</th><th>ISBN</th><th>Kệ</th><th>Bản sao</th><th>Trạng thái</th><th class="text-right">Thao tác</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="b in items" :key="b.Id">
            <td>
              <div class="font-weight-semibold">{{ b.Title }}</div>
              <div class="meta">{{ b.Author }} • {{ b.CategoryName }} • {{ b.PublicationYear || '—' }}</div>
            </td>
            <td class="mono">{{ b.Isbn }}</td>
            <td>{{ b.ShelfLocation || '—' }}</td>
            <td>{{ b.AvailableCopies }}/{{ b.TotalCopies }} còn</td>
            <td>
              <v-chip :color="b.IsAvailable ? 'success' : 'error'" variant="tonal" size="small">
                {{ b.IsAvailable ? 'Còn sách' : 'Hết sách' }}
              </v-chip>
            </td>
            <td class="text-right text-nowrap">
              <v-btn size="small" variant="text" icon="mdi-eye" :to="'/books/' + b.Id" />
              <v-btn size="small" variant="text" icon="mdi-pencil" @click="openEdit(b)" />
              <v-btn size="small" variant="text" icon="mdi-content-copy" title="Quản lý bản sao" @click="openCopies(b)" />
              <v-btn v-if="auth.isAdmin" size="small" variant="text" color="error" icon="mdi-delete-outline" @click="askDelete(b)" />
            </td>
          </tr>
          <tr v-if="!items.length"><td colspan="6" class="text-center py-8 meta">Không có đầu sách nào khớp bộ lọc.</td></tr>
        </tbody>
      </v-table></div>
      <div class="d-flex align-center justify-space-between pa-3">
        <span class="meta">{{ total }} đầu sách</span>
        <v-pagination v-if="pages > 1" v-model="q.page" :length="pages" density="compact" @update:model-value="load" />
      </div>
    </v-card>

    <!-- Dialog đầu sách -->
    <v-dialog v-model="drawer" max-width="720">
      <v-card>
        <v-card-title>{{ form.Id ? 'Sửa đầu sách' : 'Thêm đầu sách mới' }}</v-card-title>
        <v-card-text>
          <v-form ref="bookForm">
            <v-row dense>
              <v-col cols="12"><v-text-field v-model="form.Title" label="Tên sách *" :rules="[v => !!v || 'Bắt buộc']" /></v-col>
              <v-col cols="12" md="6"><v-text-field v-model="form.Author" label="Tác giả *" :rules="[v => !!v || 'Bắt buộc']" /></v-col>
              <v-col cols="12" md="6"><v-text-field v-model="form.Isbn" label="ISBN *" class="mono" :rules="[v => !!v || 'Bắt buộc']" /></v-col>
              <v-col cols="12" md="6"><v-select v-model="form.CategoryId" :items="cats" item-title="Name" item-value="Id" label="Danh mục *" /></v-col>
              <v-col cols="12" md="6"><v-text-field v-model="form.Publisher" label="Nhà xuất bản" /></v-col>
              <v-col cols="6" md="3"><v-text-field v-model.number="form.PublicationYear" label="Năm XB" type="number" /></v-col>
              <v-col cols="6" md="3"><v-select v-model="form.Language" :items="langs" label="Ngôn ngữ" /></v-col>
              <v-col cols="6" md="3"><v-text-field v-model.number="form.PageCount" label="Số trang" type="number" /></v-col>
              <v-col cols="6" md="3"><v-text-field v-model="form.ShelfLocation" label="Vị trí kệ" /></v-col>
              <v-col cols="6" md="3"><v-text-field v-model.number="form.ReplacementPrice" label="Giá thay thế khi mất (VNĐ)" type="number" /></v-col>
              <v-col cols="12"><v-textarea v-model="form.Description" label="Mô tả" rows="3" /></v-col>
            </v-row>
          </v-form>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="drawer = false">Hủy</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveBook">Lưu</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Dialog bản sao -->
    <v-dialog v-model="copyDialog" max-width="760">
      <v-card>
        <v-card-title>Bản sao — {{ copyBook?.Title }}</v-card-title>
        <v-card-text>
          <div v-if="copyBook" class="d-flex ga-2 flex-wrap mb-4">
            <v-text-field v-model="newCopy.CopyCode" label="Mã bản sao mới" class="mono" style="max-width:200px" />
            <v-text-field v-model="newCopy.ShelfLocation" label="Vị trí kệ" style="max-width:160px" />
            <v-select v-model="newCopy.Status" :items="copyStatuses" label="Trạng thái" style="max-width:180px" />
            <v-btn color="primary" class="mt-1" @click="addCopy">Thêm bản sao</v-btn>
          </div>
          <v-table density="compact">
            <thead><tr><th>Mã</th><th>Kệ</th><th>Tình trạng</th><th>Trạng thái</th><th></th></tr></thead>
            <tbody>
              <tr v-for="c in copies" :key="c.Id">
                <td class="mono">{{ c.CopyCode }}</td>
                <td>{{ c.ShelfLocation || '—' }}</td>
                <td>{{ c.Condition }}</td>
                <td><StatusChip :status="c.Status" /></td>
                <td class="text-right text-nowrap">
                  <v-btn v-if="c.Status === 'Lost' || c.Status === 'Damaged'" size="small" variant="tonal" color="success" prepend-icon="mdi-book-check-outline" @click="foundCopy(c)">Tìm thấy</v-btn>
                  <v-btn size="small" variant="text" icon="mdi-pencil" @click="openEditCopy(c)" />
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="copyDialog = false">Đóng</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Dialog sửa bản sao (thay prompt() ở P1) -->
    <v-dialog v-model="editCopyDialog" max-width="480">
      <v-card>
        <v-card-title>Sửa bản sao {{ editingCopy?.CopyCode }}</v-card-title>
        <v-card-text>
          <v-text-field v-model="copyForm.ShelfLocation" label="Vị trí kệ" class="mb-2" />
          <v-text-field v-model="copyForm.Condition" label="Tình trạng vật lý" class="mb-2" />
          <v-select v-model="copyForm.Status" :items="copyStatuses" label="Trạng thái" />
          <v-alert type="info" variant="tonal" class="mt-2">
            Đổi sang Borrowed/Reserved chỉ nên dùng khi xử lý nghiệp vụ mượn thật qua mục phiếu mượn.
          </v-alert>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="editCopyDialog = false">Hủy</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveCopy">Lưu bản sao</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="confirmDel" max-width="460">
      <v-card>
        <v-card-title>Ngừng hiển thị đầu sách?</v-card-title>
        <v-card-text>Đầu sách “{{ toDelete?.Title }}” sẽ bị soft-delete (ẩn khỏi danh mục) nếu đã có lịch sử mượn. Hành động này chỉ dành cho Quản trị.</v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="confirmDel = false">Hủy</v-btn>
          <v-btn color="error" :loading="saving" @click="doDelete">Ngừng hiển thị</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup>
import { ref, reactive, onMounted } from 'vue'
import { api, errMsg } from '../api/http'
import { useAuth } from '../stores/auth'
import StatusChip from '../components/StatusChip.vue'

const auth = useAuth()
const items = ref([])
const cats = ref([])
const total = ref(0)
const pages = ref(1)
const error = ref('')
const msg = ref('')
const saving = ref(false)
const q = reactive({ keyword: '', categoryId: null, availability: null, sort: 'title', page: 1, pageSize: 12 })
const langs = ['Tiếng Việt', 'Tiếng Anh', 'Tiếng Nhật', 'Tiếng Hàn', 'Tiếng Trung']
const copyStatuses = [
  { title: 'Còn sách', value: 'Available' }, { title: 'Đã mượn', value: 'Borrowed' }, { title: 'Đã đặt trước', value: 'Reserved' },
  { title: 'Đang sửa', value: 'Repair' }, { title: 'Đã mất', value: 'Lost' }, { title: 'Hư hỏng', value: 'Damaged' }, { title: 'Đã rút khỏi kệ', value: 'Withdrawn' },
]
const availItems = [
  { title: 'Còn sách', value: 'available' },
  { title: 'Hết sách', value: 'unavailable' },
]
const drawer = ref(false)
const form = ref({})
const copyDialog = ref(false)
const copyBook = ref(null)
const copies = ref([])
const newCopy = ref({ CopyCode: '', ShelfLocation: '', Status: 'Available' })
const editingCopy = ref(null)
const editCopyDialog = ref(false)
const copyForm = ref({ ShelfLocation: '', Condition: '', Status: 'Available' })
const confirmDel = ref(false)
const toDelete = ref(null)

let timer
function debounced() { clearTimeout(timer); q.page = 1; timer = setTimeout(load, 400) }

async function load() {
  error.value = ''
  try {
    const { data } = await api.get('/books', { params: q })
    items.value = data.Items
    total.value = data.TotalCount
    pages.value = data.TotalPages
  } catch (e) { error.value = errMsg(e) }
}

onMounted(async () => {
  cats.value = (await api.get('/categories')).data
  load()
})

function openCreate() {
  form.value = {
    Title: '', Author: '', Isbn: '', CategoryId: cats.value[0]?.Id, Publisher: '',
    PublicationYear: new Date().getFullYear(), Language: 'Tiếng Việt', PageCount: null,
    Description: '', ShelfLocation: '', CoverColor: '#14532d', ReplacementPrice: null,
  }
  drawer.value = true
}
function openEdit(b) { form.value = { ...b }; drawer.value = true }

async function saveBook() {
  saving.value = true
  error.value = ''
  try {
    if (form.value.Id) await api.put('/books/' + form.value.Id, form.value)
    else await api.post('/books', form.value)
    msg.value = 'Đã lưu đầu sách.'
    drawer.value = false
    load()
  } catch (e) { msg.value = ''; error.value = errMsg(e) } finally { saving.value = false }
}

async function openCopies(b) {
  copyBook.value = b
  const d = (await api.get('/books/' + b.Id)).data
  copies.value = d.Copies
  newCopy.value = { CopyCode: '', ShelfLocation: d.ShelfLocation || '', Status: 'Available' }
  copyDialog.value = true
}
async function addCopy() {
  try {
    await api.post(`/books/${copyBook.value.Id}/copies`, newCopy.value)
    msg.value = 'Đã thêm bản sao.'
    openCopies(copyBook.value)
    load()
  } catch (e) { error.value = errMsg(e) }
}
function openEditCopy(c) {
  editingCopy.value = c
  copyForm.value = { ShelfLocation: c.ShelfLocation || '', Condition: c.Condition || '', Status: c.Status }
  editCopyDialog.value = true
}
async function foundCopy(c) {
  try {
    await api.post('/book-copies/' + c.Id + '/found', { Note: 'Tìm thấy và đưa về kệ (P4)' })
    msg.value = 'Đã đánh dấu bản sao ' + c.CopyCode + ' tìm thấy và đưa về kệ. Lịch sử bồi thường được giữ nguyên.'
    openCopies(copyBook.value); load()
  } catch (e) { error.value = errMsg(e) }
}
async function saveCopy() {
  saving.value = true
  try {
    await api.put('/book-copies/' + editingCopy.value.Id, copyForm.value)
    msg.value = 'Đã cập nhật bản sao.'
    editCopyDialog.value = false
    openCopies(copyBook.value)
    load()
  } catch (e) { error.value = errMsg(e) } finally { saving.value = false }
}
function askDelete(b) { toDelete.value = b; confirmDel.value = true }
async function doDelete() {
  saving.value = true
  try {
    const { data } = await api.delete('/books/' + toDelete.value.Id)
    msg.value = data.message
    confirmDel.value = false
    load()
  } catch (e) { error.value = errMsg(e) } finally { saving.value = false }
}
</script>
