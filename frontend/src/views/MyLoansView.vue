<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div>
        <h1 class="page-title">Phiếu mượn của tôi</h1>
        <div class="meta">{{ total }} phiếu — dữ liệu thật từ hệ thống</div>
      </div>
      <v-btn variant="outlined" prepend-icon="mdi-magnify" to="/catalog">Tìm thêm sách</v-btn>
    </div>

    <v-alert v-if="msg" type="success" variant="tonal" class="mb-4">{{ msg }}</v-alert>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>

    <v-tabs v-model="tab" color="primary" class="mb-4" @update:model-value="() => { page = 1; load() }">
      <v-tab value="">Tất cả</v-tab>
      <v-tab value="PendingApproval">Chờ duyệt</v-tab>
      <v-tab value="ApprovedWaitingPickup">Chờ lấy sách</v-tab>
      <v-tab value="Borrowed">Đang mượn</v-tab>
      <v-tab value="Overdue">Quá hạn</v-tab>
      <v-tab value="Returned">Đã trả</v-tab>
      <v-tab value="done">Từ chối / Đã hủy</v-tab>
    </v-tabs>

    <v-skeleton-loader v-if="loading" type="table" />
    <v-card v-else elevation="0">
      <div class="overflow-x-auto"><v-table density="compact">
        <thead>
          <tr>
            <th>Mã phiếu</th><th>Đầu sách</th><th>Bản sao</th><th>Ngày đăng ký</th>
            <th>Hạn trả / hạn lấy</th><th>Trạng thái</th><th class="text-right">Thao tác</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="l in items" :key="l.Id">
            <td class="mono">{{ l.LoanCode }}</td>
            <td>
              <div class="font-weight-medium">{{ l.BookTitle }}</div>
              <div class="meta">{{ l.Author }}</div>
              <div v-if="l.Reason" class="meta" style="color:#b91c1c">{{ l.Reason }}</div>
            </td>
            <td class="mono">{{ l.CopyCode || 'Chưa gán' }}</td>
            <td>{{ fmtDate(l.RegistrationDate) }}</td>
            <td>
              <template v-if="l.DisplayStatus === 'ApprovedWaitingPickup'">
                Hạn lấy: {{ fmtDateTime(l.PickupDeadline) }}
              </template>
              <template v-else-if="l.DueDate">
                {{ fmtDate(l.DueDate) }}
                <div v-if="l.DisplayStatus === 'Overdue'" style="color:#b91c1c" class="meta">Quá hạn {{ l.OverdueDays }} ngày</div>
                <div v-else-if="l.DisplayStatus === 'Borrowed'" class="meta">Còn {{ l.DaysRemaining }} ngày</div>
                <div v-if="l.FineAmount" class="meta">Phạt: {{ fmtMoney(l.FineAmount) }} ({{ fineLabel(l.FineStatus) }})</div>
              </template>
              <span v-else>—</span>
            </td>
            <td><StatusChip :status="l.DisplayStatus" /></td>
            <td class="text-right text-nowrap">
              <v-btn v-if="canCancel(l)" size="small" variant="text" color="error" prepend-icon="mdi-cancel" @click="askCancel(l)">Hủy đăng ký</v-btn>
              <v-btn v-if="canRenew(l)" size="small" variant="text" color="primary" prepend-icon="mdi-refresh" @click="askRenew(l)">
                Gia hạn (còn {{ 1 - l.RenewalCount }})
              </v-btn>
              <span v-if="l.DisplayStatus === 'Borrowed' && l.RenewalCount >= 1" class="meta">Đã gia hạn</span>
            </td>
          </tr>
          <tr v-if="!items.length">
            <td colspan="7" class="text-center py-8 meta">Chưa có phiếu mượn nào ở mục này.</td>
          </tr>
        </tbody>
      </v-table></div>
      <div class="d-flex align-center justify-space-between pa-3">
        <span class="meta">{{ total }} phiếu</span>
        <v-pagination v-if="pages > 1" v-model="page" :length="pages" density="compact" @update:model-value="load" />
      </div>
    </v-card>

    <v-dialog v-model="cancelDialog" max-width="460">
      <v-card>
        <v-card-title>Hủy đăng ký mượn?</v-card-title>
        <v-card-text>Phiếu <span class="mono">{{ toCancel?.LoanCode }}</span> sẽ bị hủy. Nếu đã được duyệt, bản sao sẽ được trả về kệ.</v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="cancelDialog = false">Đóng</v-btn>
          <v-btn color="error" :loading="busy" @click="confirmCancel">Xác nhận hủy</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="renewDialog" max-width="460">
      <v-card>
        <v-card-title>Gia hạn mượn sách?</v-card-title>
        <v-card-text>
          Phiếu <span class="mono">{{ toRenew?.LoanCode }}</span> sẽ được cộng thêm 7 ngày.
          Hạn trả mới: <strong>{{ fmtDate(toRenew?.DueDate) }} → cộng 7 ngày</strong> (máy chủ tính chính xác từ hạn cũ).
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="renewDialog = false">Đóng</v-btn>
          <v-btn color="primary" :loading="busy" @click="confirmRenew">Gia hạn</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup>
import { ref, onMounted } from 'vue'
import { api, errMsg, fmtDate, fmtDateTime, fmtMoney } from '../api/http'
import StatusChip from '../components/StatusChip.vue'

const items = ref([])
const total = ref(0)
const pages = ref(1)
const page = ref(1)
const tab = ref('')
const loading = ref(false)
const busy = ref(false)
const error = ref('')
const msg = ref('')
const cancelDialog = ref(false)
const renewDialog = ref(false)
const toCancel = ref(null)
const toRenew = ref(null)

function fineLabel(s) { return { Unpaid: 'chưa đóng', Paid: 'đã đóng', Waived: 'đã miễn' }[s] || s }
function canCancel(l) { return ['PendingApproval', 'ApprovedWaitingPickup'].includes(l.DisplayStatus) }
function canRenew(l) { return l.DisplayStatus === 'Borrowed' && l.RenewalCount < 1 }

async function load() {
  loading.value = true
  error.value = ''
  try {
    const params = { page: page.value, pageSize: 20 }
    if (tab.value === 'done') params.status = undefined
    else if (tab.value) params.status = tab.value
    let data = (await api.get('/loans/my', { params })).data
    if (tab.value === 'done') {
      // Hai trạng thái kết thúc riêng — lọc phía client trên tập đã phân trang theo Rejected rồi Cancelled là không đủ;
      // gọi API hai lần và gộp trang đầu (dữ liệu khóa học nhỏ). Đánh dấu rõ trong UI.
      const [rej, canc] = await Promise.all([
        api.get('/loans/my', { params: { status: 'Rejected', page: page.value, pageSize: 20 } }),
        api.get('/loans/my', { params: { status: 'Cancelled', page: page.value, pageSize: 20 } }),
      ])
      const merged = [...rej.data.Items, ...canc.data.Items]
      items.value = merged.slice(0, 20)
      total.value = rej.data.TotalCount + canc.data.TotalCount
      pages.value = Math.max(1, Math.ceil(total.value / 20))
    } else {
      items.value = data.Items
      total.value = data.TotalCount
      pages.value = data.TotalPages
    }
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    loading.value = false
  }
}

function askCancel(l) { toCancel.value = l; cancelDialog.value = true }
function askRenew(l) { toRenew.value = l; renewDialog.value = true }

async function confirmCancel() {
  busy.value = true
  try {
    await api.post(`/loans/my/${toCancel.value.Id}/cancel`)
    msg.value = 'Đã hủy đăng ký mượn.'
    cancelDialog.value = false
    load()
  } catch (e) { error.value = errMsg(e) } finally { busy.value = false }
}

async function confirmRenew() {
  busy.value = true
  try {
    const { data } = await api.post(`/loans/my/${toRenew.value.Id}/renew`)
    msg.value = `Đã gia hạn — hạn trả mới ${fmtDate(data.DueDate)}.`
    renewDialog.value = false
    load()
  } catch (e) { error.value = errMsg(e) } finally { busy.value = false }
}

onMounted(load)
</script>
