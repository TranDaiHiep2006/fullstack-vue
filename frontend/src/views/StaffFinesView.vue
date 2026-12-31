<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div>
        <h1 class="page-title">Quản lý phạt</h1>
        <div class="meta">Ghi nhận đóng phạt; miễn phạt chỉ Admin với lý do bắt buộc</div>
      </div>
      <v-chip color="error" variant="tonal" size="large">Chưa đóng: {{ fmtMoney(unpaidTotal) }} (trang này: {{ unpaidOnPage }})</v-chip>
    </div>

    <v-alert v-if="msg" type="success" variant="tonal" class="mb-4">{{ msg }}</v-alert>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>

    <v-card elevation="0" class="pa-4 mb-4">
      <v-row dense>
        <v-col cols="12" md="4">
          <v-text-field v-model="keyword" label="Tìm mã sinh viên / tên / mã phiếu" prepend-inner-icon="mdi-magnify" clearable @update:model-value="debounced" />
        </v-col>
        <v-col cols="6" md="3">
          <v-select v-model="status" :items="statuses" label="Trạng thái" clearable @update:model-value="() => { page = 1; load() }" />
        </v-col>
        <v-col cols="6" md="2"><VnDateInput v-model="from" label="Từ ngày (dd/MM/yyyy)" @update:model-value="() => { page = 1; load() }" /></v-col>
        <v-col cols="6" md="2"><VnDateInput v-model="to" label="Đến ngày (dd/MM/yyyy)" @update:model-value="() => { page = 1; load() }" /></v-col>
      </v-row>
    </v-card>

    <v-skeleton-loader v-if="loading" type="table" />
    <v-card v-else elevation="0">
      <div class="overflow-x-auto"><v-table density="compact">
        <thead>
          <tr><th>Mã phiếu</th><th>Sinh viên</th><th>Đầu sách</th><th>Tạo phạt</th><th>Cách tính</th><th>Tiền phạt</th><th>Trạng thái</th><th class="text-right">Thao tác</th></tr>
        </thead>
        <tbody>
          <tr v-for="f in items" :key="f.Id">
            <td class="mono">{{ f.LoanCode }}</td>
            <td>
              <div class="font-weight-medium">{{ f.StudentName }}</div>
              <div class="meta mono">{{ f.StudentCode }}</div>
            </td>
            <td>
              <div>{{ f.BookTitle }}</div>
              <div class="meta mono">{{ f.CopyCode || '' }}</div>
            </td>
            <td>{{ fmtDate(f.CreatedAt) }}</td>
            <td><v-chip size="small" variant="tonal" :color="f.ChargeType === 'LostBook' ? 'deep-purple' : f.ChargeType === 'DamagedBook' ? 'orange' : 'error'" class="mb-1">{{ chargeLabel(f.ChargeType) }}</v-chip><div class="meta">{{ f.ChargeType === 'Overdue' ? (f.OverdueDays + ' × ' + fmtMoney(f.DailyRate)) : (f.Reason || 'Bồi thường') }}</div></td>
            <td class="font-weight-bold">{{ fmtMoney(f.Amount) }}</td>
            <td><StatusChip :status="f.Status" /></td>
            <td class="text-right text-nowrap">
              <template v-if="f.Status === 'Unpaid'">
                <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-cash-check" @click="askPay(f)">Thu tiền</v-btn>
                <v-btn v-if="auth.isAdmin" size="small" color="warning" variant="text" prepend-icon="mdi-heart-off" @click="askWaive(f)">Miễn phạt</v-btn>
                <span v-else class="meta">Miễn phạt: chỉ Admin</span>
              </template>
              <span v-else class="meta">{{ f.PaymentMethod || f.Note || '' }}</span>
            </td>
          </tr>
          <tr v-if="!items.length"><td colspan="8" class="text-center py-8 meta">Không có khoản phạt nào khớp bộ lọc.</td></tr>
        </tbody>
      </v-table></div>
      <div class="d-flex align-center justify-space-between pa-3">
        <span class="meta">{{ total }} khoản phạt • Tổng chưa đóng (trang này): {{ fmtMoney(unpaidTotalOnPageAmount) }}</span>
        <v-pagination v-if="pages > 1" v-model="page" :length="pages" density="compact" @update:model-value="load" />
      </div>
    </v-card>

    <v-dialog v-model="payDialog" max-width="480">
      <v-card>
        <v-card-title>Thu phạt — {{ toPay?.LoanCode }}</v-card-title>
        <v-card-text>
          <div class="mb-3">Số tiền: <strong>{{ fmtMoney(toPay?.Amount) }}</strong> ({{ toPay?.OverdueDays }} ngày × {{ fmtMoney(toPay?.DailyRate) }})</div>
          <v-select v-model="payMethod" :items="['Tiền mặt', 'Chuyển khoản', 'Quẹt thẻ']" label="Phương thức" />
          <v-textarea v-model="payNote" label="Ghi chú (tùy chọn)" rows="2" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="payDialog = false">Hủy</v-btn>
          <v-btn color="primary" :loading="busy" @click="confirmPay">Xác nhận đã thu</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="waiveDialog" max-width="480">
      <v-card>
        <v-card-title>Miễn phạt — {{ toWaive?.LoanCode }}</v-card-title>
        <v-card-text>
          <div class="mb-3">Số tiền sẽ miễn: <strong>{{ fmtMoney(toWaive?.Amount) }}</strong></div>
          <v-textarea v-model="waiveReason" label="Lý do miễn phạt (bắt buộc)" rows="3" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="waiveDialog = false">Hủy</v-btn>
          <v-btn color="warning" :disabled="!waiveReason.trim()" :loading="busy" @click="confirmWaive">Xác nhận miễn phạt</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { api, errMsg, fmtDate, fmtMoney, chargeTypeLabel } from '../api/http'
import { useAuth } from '../stores/auth'
import StatusChip from '../components/StatusChip.vue'
import VnDateInput from '../components/VnDateInput.vue'

const auth = useAuth()
const items = ref([])
const total = ref(0)
const pages = ref(1)
const page = ref(1)
const keyword = ref('')
const status = ref(null)
const from = ref('')
const to = ref('')
const loading = ref(false)
const busy = ref(false)
const error = ref('')
const msg = ref('')
const statuses = [
  { title: 'Chưa đóng', value: 'Unpaid' },
  { title: 'Đã đóng', value: 'Paid' },
  { title: 'Đã miễn', value: 'Waived' },
]
const payDialog = ref(false)
const waiveDialog = ref(false)
const toPay = ref(null)
const toWaive = ref(null)
const payMethod = ref('Tiền mặt')
const payNote = ref('')
const waiveReason = ref('')

const unpaidOnPage = computed(() => items.value.filter((f) => f.Status === 'Unpaid').length)
const unpaidTotalOnPageAmount = computed(() => items.value.filter((f) => f.Status === 'Unpaid').reduce((s, f) => s + f.Amount, 0))
const unpaidTotal = computed(() => unpaidTotalOnPageAmount.value) // numeric; template formats once

let timer
function debounced() { clearTimeout(timer); page.value = 1; timer = setTimeout(load, 400) }

async function load() {
  loading.value = true
  error.value = ''
  try {
    const params = { page: page.value, pageSize: 20, keyword: keyword.value || undefined }
    if (status.value) params.status = status.value
    if (from.value) params.from = from.value
    if (to.value) params.to = to.value
    const { data } = await api.get('/fines', { params })
    items.value = data.Items
    total.value = data.TotalCount
    pages.value = data.TotalPages
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    loading.value = false
  }
}

function askPay(f) { toPay.value = f; payMethod.value = 'Tiền mặt'; payNote.value = ''; payDialog.value = true }
function askWaive(f) { toWaive.value = f; waiveReason.value = ''; waiveDialog.value = true }

async function confirmPay() {
  busy.value = true
  try {
    await api.post(`/fines/${toPay.value.Id}/pay`, { PaymentMethod: payMethod.value, Note: payNote.value || null })
    msg.value = `Đã ghi nhận đóng phạt ${fmtMoney(toPay.value.Amount)} cho phiếu ${toPay.value.LoanCode}.`
    payDialog.value = false
    load()
  } catch (e) {
    error.value = errMsg(e)
  } finally { busy.value = false }
}

async function confirmWaive() {
  busy.value = true
  try {
    await api.post(`/fines/${toWaive.value.Id}/waive`, { Reason: waiveReason.value.trim() })
    msg.value = `Đã miễn phạt ${fmtMoney(toWaive.value.Amount)} cho phiếu ${toWaive.value.LoanCode}.`
    waiveDialog.value = false
    load()
  } catch (e) {
    error.value = errMsg(e)
  } finally { busy.value = false }
}

function chargeLabel(t) { return chargeTypeLabel(t) }
onMounted(load)
</script>
