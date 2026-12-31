<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div>
        <h1 class="page-title">{{ mode === 'pending' ? 'Hàng chờ duyệt mượn' : 'Quản lý phiếu mượn' }}</h1>
        <div class="meta">{{ total }} phiếu — duyệt / lấy sách / theo dõi từ dữ liệu thật</div>
      </div>
      <v-btn-toggle v-if="mode === 'pending'" v-model="queueTab" density="compact" @update:model-value="() => { page = 1; load() }">
        <v-btn value="PendingApproval" size="small">Chờ duyệt</v-btn>
        <v-btn value="ApprovedWaitingPickup" size="small">Chờ lấy sách</v-btn>
      </v-btn-toggle>
    </div>

    <v-alert v-if="msg" type="success" variant="tonal" class="mb-4">{{ msg }}</v-alert>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>

    <v-card elevation="0" class="pa-4 mb-4">
      <v-row dense>
        <v-col cols="12" md="4">
          <v-text-field v-model="keyword" label="Tìm mã phiếu / mã sinh viên / tên / đầu sách" prepend-inner-icon="mdi-magnify" clearable @update:model-value="debounced" />
        </v-col>
        <v-col cols="6" md="2" v-if="mode !== 'pending'">
          <v-select v-model="statusFilter" :items="statuses" label="Trạng thái" clearable @update:model-value="() => { page = 1; load() }" />
        </v-col>
        <v-col cols="6" md="2" v-if="mode !== 'pending'">
          <v-checkbox v-model="overdueOnly" label="Chỉ quá hạn" density="compact" @update:model-value="() => { page = 1; load() }" />
        </v-col>
        <v-col cols="6" md="2"><VnDateInput v-model="from" label="Từ ngày (dd/MM/yyyy)" @update:model-value="() => { page = 1; load() }" /></v-col>
        <v-col cols="6" md="2"><VnDateInput v-model="to" label="Đến ngày (dd/MM/yyyy)" @update:model-value="() => { page = 1; load() }" /></v-col>
      </v-row>
    </v-card>

    <v-skeleton-loader v-if="loading" type="table" />
    <v-card v-else elevation="0">
      <div class="overflow-x-auto"><v-table density="compact">
        <thead>
          <tr><th>Mã phiếu</th><th>Sinh viên</th><th>Đầu sách</th><th>Bản sao</th><th>Ngày đăng ký</th><th>Hạn</th><th>Trạng thái</th><th class="text-right">Thao tác</th></tr>
        </thead>
        <tbody>
          <tr v-for="l in items" :key="l.Id">
            <td class="mono">{{ l.LoanCode }}</td>
            <td>
              <div class="font-weight-medium">{{ l.StudentName }}</div>
              <div class="meta mono">{{ l.StudentCode }} • {{ l.ClassCode || '' }}</div>
            </td>
            <td>
              <div>{{ l.BookTitle }}</div>
              <div class="meta">{{ l.Author }}</div>
              <div v-if="l.Reason" class="meta" style="color:#b91c1c">{{ l.Reason }}</div>
            </td>
            <td class="mono">{{ l.CopyCode || '—' }}</td>
            <td>{{ fmtDate(l.RegistrationDate) }}</td>
            <td>
              <template v-if="l.DisplayStatus === 'ApprovedWaitingPickup'">Lấy trước {{ fmtDateTime(l.PickupDeadline) }}</template>
              <template v-else-if="l.DueDate">
                {{ fmtDate(l.DueDate) }}
                <div v-if="l.DisplayStatus === 'Overdue'" style="color:#b91c1c" class="meta">Quá hạn {{ l.OverdueDays }} ngày</div>
                <div v-else-if="l.DisplayStatus === 'Borrowed'" class="meta">Còn {{ l.DaysRemaining }} ngày</div>
              </template>
              <span v-else>—</span>
            </td>
            <td><StatusChip :status="l.DisplayStatus" /></td>
            <td class="text-right text-nowrap">
              <template v-if="l.DisplayStatus === 'PendingApproval'">
                <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-check" @click="approve(l)">Duyệt</v-btn>
                <v-btn size="small" color="error" variant="text" prepend-icon="mdi-close" @click="askReject(l)">Từ chối</v-btn>
              </template>
              <v-btn v-else-if="l.DisplayStatus === 'ApprovedWaitingPickup'" size="small" color="primary" variant="tonal" prepend-icon="mdi-book-open-variant" @click="pickup(l)">Xác nhận lấy sách</v-btn>
              <template v-else-if="l.DisplayStatus === 'Borrowed' || l.DisplayStatus === 'Overdue'">
                <v-btn size="small" color="error" variant="tonal" prepend-icon="mdi-book-remove-outline" @click="askMark(l, 'Lost')">Báo mất</v-btn>
                <v-btn size="small" color="warning" variant="tonal" prepend-icon="mdi-book-alert-outline" @click="askMark(l, 'Damaged')">Báo hư</v-btn>
              </template>
            </td>
          </tr>
          <tr v-if="!items.length"><td colspan="8" class="text-center py-8 meta">Không có phiếu nào khớp bộ lọc.</td></tr>
        </tbody>
      </v-table></div>
      <div class="d-flex align-center justify-space-between pa-3">
        <span class="meta">{{ total }} phiếu</span>
        <v-pagination v-if="pages > 1" v-model="page" :length="pages" density="compact" @update:model-value="load" />
      </div>
    </v-card>

    <v-dialog v-model="rejectDialog" max-width="520">
      <v-card>
        <v-card-title>Từ chối phiếu {{ toReject?.LoanCode }}</v-card-title>
        <v-card-text>
          <v-textarea v-model="rejectReason" label="Lý do từ chối (bắt buộc)" rows="3" :rules="[v => !!v?.trim() || 'Bắt buộc nhập lý do']" />
          <div class="meta">Sinh viên sẽ nhận thông báo kèm lý do này.</div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="rejectDialog = false">Hủy</v-btn>
          <v-btn color="error" :disabled="!rejectReason.trim()" :loading="busy" @click="confirmReject">Xác nhận từ chối</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
    <v-dialog v-model="markDialog" max-width="520">
      <v-card>
        <v-card-title>{{ markOutcome === 'Lost' ? 'Báo mất sách' : 'Báo hư hỏng sách' }} — {{ toMark?.LoanCode }}</v-card-title>
        <v-card-text>
          <div class="meta mb-3">{{ toMark?.StudentName }} • {{ toMark?.BookTitle }} • Bản sao <span class="mono">{{ toMark?.CopyCode }}</span></div>
          <v-text-field v-model.number="markAmount" label="Tiền bồi thường (VNĐ) *" type="number" />
          <v-textarea v-if="markOutcome === 'Damaged'" v-model="markCondition" label="Tình trạng hư hỏng" rows="2" />
          <v-textarea v-model="markReason" label="Lý do / ghi chú" rows="2" />
          <div class="meta">Khoản bồi thường tạo riêng, trạng thái Chưa đóng; phạt quá hạn nếu có vẫn riêng. Bản sao mất/hư không được gán cho đặt trước.</div>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="markDialog = false">Hủy</v-btn><v-btn color="error" :disabled="!markAmount || markAmount <= 0" :loading="busy" @click="confirmMark">Xác nhận</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup>
import { ref, onMounted } from 'vue'
import { useRoute } from 'vue-router'
import { api, errMsg, fmtDate, fmtDateTime, loanStatusLabel } from '../api/http'
import StatusChip from '../components/StatusChip.vue'
import VnDateInput from '../components/VnDateInput.vue'

const props = defineProps({ mode: { type: String, default: 'all' } })
const items = ref([])
const total = ref(0)
const pages = ref(1)
const page = ref(1)
const keyword = ref('')
const statusFilter = ref(null)
const from = ref('')
const to = ref('')
const overdueOnly = ref(false)
const route = useRoute()
const queueTab = ref(route.query.tab || 'PendingApproval')
const loading = ref(false)
const busy = ref(false)
const error = ref('')
const msg = ref('')
const rejectDialog = ref(false)
const toReject = ref(null)
const rejectReason = ref('')
const markDialog = ref(false); const toMark = ref(null); const markOutcome = ref('Lost'); const markAmount = ref(null); const markReason = ref(''); const markCondition = ref('')
const statuses = [
  { title: 'Chờ duyệt', value: 'PendingApproval' },
  { title: 'Chờ lấy sách', value: 'ApprovedWaitingPickup' },
  { title: 'Đang mượn', value: 'Borrowed' },
  { title: 'Quá hạn', value: 'Overdue' },
  { title: 'Đã trả', value: 'Returned' },
  { title: 'Đã từ chối', value: 'Rejected' },
  { title: 'Đã hủy', value: 'Cancelled' },
  { title: 'Đã báo mất', value: 'Lost' },
]

let timer
function debounced() { clearTimeout(timer); page.value = 1; timer = setTimeout(load, 400) }

async function load() {
  loading.value = true
  error.value = ''
  try {
    const params = { page: page.value, pageSize: 20, keyword: keyword.value || undefined }
    if (props.mode === 'pending') params.status = queueTab.value
    else {
      if (statusFilter.value) params.status = statusFilter.value
      if (overdueOnly.value) params.overdueOnly = true
    }
    if (from.value) params.from = from.value
    if (to.value) params.to = to.value
    const { data } = await api.get('/loans', { params })
    items.value = data.Items
    total.value = data.TotalCount
    pages.value = data.TotalPages
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    loading.value = false
  }
}

async function approve(l) {
  busy.value = true
  error.value = ''
  msg.value = ''
  try {
    const { data } = await api.post(`/loans/${l.Id}/approve`)
    msg.value = `Đã duyệt phiếu ${data.LoanCode} — gán bản sao ${data.CopyCode}, hạn lấy ${fmtDateTime(data.PickupDeadline)}.`
    load()
  } catch (e) {
    error.value = errMsg(e)
  } finally { busy.value = false }
}

async function pickup(l) {
  busy.value = true
  error.value = ''
  msg.value = ''
  try {
    const { data } = await api.post(`/loans/${l.Id}/pickup`)
    msg.value = `Đã xác nhận lấy sách cho phiếu ${data.LoanCode} — hạn trả ${fmtDate(data.DueDate)}.`
    load()
  } catch (e) {
    error.value = errMsg(e)
  } finally { busy.value = false }
}

function askReject(l) { toReject.value = l; rejectReason.value = ''; error.value = ''; rejectDialog.value = true }
async function confirmReject() {
  busy.value = true
  try {
    await api.post(`/loans/${toReject.value.Id}/reject`, { Reason: rejectReason.value.trim() })
    msg.value = `Đã từ chối phiếu ${toReject.value.LoanCode}.`
    rejectDialog.value = false
    load()
  } catch (e) {
    error.value = errMsg(e)
  } finally { busy.value = false }
}

function askMark(l, outcome) { toMark.value = l; markOutcome.value = outcome; markAmount.value = null; markReason.value = ''; markCondition.value = ''; markDialog.value = true }
async function confirmMark() {
  busy.value = true; error.value = ''
  try {
    const url = markOutcome.value === 'Lost' ? `/loans/${toMark.value.Id}/mark-lost` : `/loans/${toMark.value.Id}/mark-damaged`
    const body = markOutcome.value === 'Lost' ? { CompensationAmount: markAmount.value, Reason: markReason.value || null } : { CompensationAmount: markAmount.value, Reason: markReason.value || null, Condition: markCondition.value || null }
    await api.post(url, body)
    msg.value = markOutcome.value === 'Lost' ? `Đã báo mất phiếu ${toMark.value.LoanCode}.` : `Đã ghi nhận hư hỏng phiếu ${toMark.value.LoanCode}.`
    markDialog.value = false; load()
  } catch (e) { error.value = errMsg(e) } finally { busy.value = false }
}
onMounted(load)
</script>
