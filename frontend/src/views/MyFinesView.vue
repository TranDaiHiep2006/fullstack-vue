<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div>
        <h1 class="page-title">Phạt của tôi</h1>
        <div class="meta">Chi tiết tính phạt từ dữ liệu thật — đóng phạt trực tiếp tại quầy thư viện</div>
      </div>
      <v-chip color="error" variant="tonal" size="large">Chưa đóng: {{ fmtMoney(unpaidTotal) }}</v-chip>
    </div>

    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-alert type="info" variant="tonal" class="mb-4">
      Hệ thống không thu tiền trực tuyến. Thủ thư sẽ ghi nhận đóng phạt sau khi bạn nộp tại quầy; trạng thái bên dưới sẽ tự cập nhật.
    </v-alert>

    <v-card elevation="0" class="pa-4 mb-4">
      <v-row dense>
        <v-col cols="12" md="4">
          <v-select v-model="status" :items="statuses" label="Trạng thái" clearable @update:model-value="() => { page = 1; load() }" />
        </v-col>
      </v-row>
    </v-card>

    <v-skeleton-loader v-if="loading" type="table" />
    <v-card v-else elevation="0">
      <v-table density="compact">
        <thead>
          <tr><th>Mã phiếu</th><th>Đầu sách</th><th>Ngày tạo phạt</th><th>Cách tính</th><th>Tiền phạt</th><th>Trạng thái</th><th></th></tr>
        </thead>
        <tbody>
          <tr v-for="f in items" :key="f.Id">
            <td class="mono">{{ f.LoanCode }}</td>
            <td>
              <div class="font-weight-medium">{{ f.BookTitle }}</div>
              <div class="meta mono">{{ f.CopyCode || '' }}</div>
            </td>
            <td>{{ fmtDate(f.CreatedAt) }}</td>
            <td>
              <div><v-chip size="small" variant="tonal" :color="f.ChargeType === 'LostBook' ? 'deep-purple' : f.ChargeType === 'DamagedBook' ? 'orange' : 'error'" class="mb-1">{{ chargeTypeLabel(f.ChargeType) }}</v-chip></div><div v-if="f.ChargeType === 'Overdue'">{{ f.OverdueDays }} ngày × {{ fmtMoney(f.DailyRate) }}</div><div v-else class="meta">{{ f.Reason || 'Khoản bồi thường' }}</div>
              <div class="meta">Hạn trả {{ fmtDate(f.DueDate) }} → trả {{ fmtDate(f.ReturnDate) }}</div>
            </td>
            <td class="font-weight-bold">{{ fmtMoney(f.Amount) }}</td>
            <td><StatusChip :status="f.Status" /></td>
            <td class="text-right">
              <v-btn size="small" variant="text" prepend-icon="mdi-receipt-text-outline" @click="openDetail(f)">Chi tiết</v-btn>
            </td>
          </tr>
          <tr v-if="!items.length"><td colspan="7" class="text-center py-8 meta">Không có khoản phạt nào.</td></tr>
        </tbody>
      </v-table>
      <div class="d-flex align-center justify-space-between pa-3">
        <span class="meta">{{ total }} khoản phạt</span>
        <v-pagination v-if="pages > 1" v-model="page" :length="pages" density="compact" @update:model-value="load" />
      </div>
    </v-card>

    <v-dialog v-model="detailDialog" max-width="540">
      <v-card v-if="selected">
        <v-card-title>Chi tiết phạt — {{ selected.LoanCode }}</v-card-title>
        <v-card-text>
          <v-table density="compact">
            <tbody>
              <tr><td class="meta">Đầu sách</td><td>{{ selected.BookTitle }} ({{ selected.CopyCode || '—' }})</td></tr>
              <tr><td class="meta">Hạn trả</td><td>{{ fmtDate(selected.DueDate) }}</td></tr>
              <tr><td class="meta">Ngày trả thực tế</td><td>{{ fmtDate(selected.ReturnDate) }}</td></tr>
              <tr><td class="meta">Số ngày quá hạn</td><td>{{ selected.OverdueDays }} ngày</td></tr>
              <tr><td class="meta">Đơn giá</td><td>{{ fmtMoney(selected.DailyRate) }} / ngày / cuốn</td></tr>
              <tr><td class="meta">Thành tiền</td><td class="font-weight-bold">{{ selected.OverdueDays }} × {{ fmtMoney(selected.DailyRate) }} = {{ fmtMoney(selected.Amount) }}</td></tr>
              <tr><td class="meta">Lý do hệ thống</td><td>{{ selected.Reason || '—' }}</td></tr>
              <tr><td class="meta">Trạng thái</td><td><StatusChip :status="selected.Status" /></td></tr>
              <tr v-if="selected.PaymentMethod"><td class="meta">Phương thức đóng</td><td>{{ selected.PaymentMethod }} — {{ fmtDate(selected.PaidDate) }}</td></tr>
              <tr v-if="selected.Note"><td class="meta">Ghi chú</td><td>{{ selected.Note }}</td></tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="detailDialog = false">Đóng</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { api, errMsg, fmtDate, fmtMoney, chargeTypeLabel } from '../api/http'
import StatusChip from '../components/StatusChip.vue'

const items = ref([])
const total = ref(0)
const pages = ref(1)
const page = ref(1)
const status = ref(null)
const loading = ref(false)
const error = ref('')
const detailDialog = ref(false)
const selected = ref(null)
const statuses = [
  { title: 'Chưa đóng', value: 'Unpaid' },
  { title: 'Đã đóng', value: 'Paid' },
  { title: 'Đã miễn', value: 'Waived' },
]
const unpaidTotal = computed(() => items.value.filter((f) => f.Status === 'Unpaid').reduce((s, f) => s + f.Amount, 0))

async function load() {
  loading.value = true
  error.value = ''
  try {
    const params = { page: page.value, pageSize: 20 }
    if (status.value) params.status = status.value
    const { data } = await api.get('/fines/my', { params })
    items.value = data.Items
    total.value = data.TotalCount
    pages.value = data.TotalPages
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    loading.value = false
  }
}

function openDetail(f) { selected.value = f; detailDialog.value = true }
onMounted(load)
</script>
