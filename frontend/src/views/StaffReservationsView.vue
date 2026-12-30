<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div><h1 class="page-title">Hàng chờ đặt trước</h1><div class="meta">{{ total }} lượt — FIFO theo thời điểm tạo, theo từng đầu sách</div></div>
      <v-btn-toggle v-model="status" density="compact" @update:model-value="() => { page=1; load() }">
        <v-btn value="ReadyForPickup" size="small">Chờ lấy</v-btn><v-btn value="Waiting" size="small">Đang chờ</v-btn><v-btn value="" size="small">Tất cả</v-btn>
      </v-btn-toggle>
    </div>
    <v-alert v-if="msg" type="success" variant="tonal" class="mb-4">{{ msg }}</v-alert>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-card elevation="0" class="pa-4 mb-4"><v-row dense>
      <v-col cols="12" md="6"><v-text-field v-model="keyword" label="Tìm sinh viên / mã SV / tên sách / mã bản sao" prepend-inner-icon="mdi-magnify" clearable @update:model-value="debounced" /></v-col>
      <v-col cols="12" md="6"><v-select v-model="statusFilter" :items="statuses" label="Trạng thái" clearable @update:model-value="() => { page=1; load() }" /></v-col>
    </v-row></v-card>
    <v-skeleton-loader v-if="loading" type="table" />
    <v-card v-else elevation="0">
      <div class="overflow-x-auto"><v-table density="compact">
        <thead><tr><th>Sinh viên</th><th>Đầu sách</th><th>Thứ tự hàng</th><th>Ngày đặt</th><th>Hạn lấy</th><th>Trạng thái</th><th class="text-right">Thao tác</th></tr></thead>
        <tbody>
          <tr v-for="r in items" :key="r.Id">
            <td><div class="font-weight-medium">{{ r.StudentName }}</div><div class="meta mono">{{ r.StudentCode }} • {{ r.ClassCode || '' }}</div></td>
            <td><div>{{ r.BookTitle }}</div><div class="meta">{{ r.Author }}<span v-if="r.CopyCode"> • <span class="mono">{{ r.CopyCode }}</span></span></div></td>
            <td>{{ r.QueuePosition || '—' }} / {{ r.QueueLength }}</td>
            <td>{{ fmtDate(r.CreatedAt) }}</td>
            <td>{{ r.PickupDeadline ? fmtDateTime(r.PickupDeadline) : '—' }}<div v-if="r.Reason" class="meta">{{ r.Reason }}</div></td>
            <td><StatusChip :status="r.Status" /></td>
            <td class="text-right text-nowrap">
              <template v-if="r.Status==='ReadyForPickup'">
                <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-book-open-variant" @click="askPickup(r)">Xác nhận lấy sách</v-btn>
                <v-btn size="small" color="error" variant="text" @click="askCancel(r)">Hủy</v-btn>
              </template>
              <v-btn v-else-if="r.Status==='Waiting'" size="small" color="error" variant="text" prepend-icon="mdi-cancel" @click="askCancel(r)">Hủy đặt trước</v-btn>
              <span v-else class="meta">—</span>
            </td>
          </tr>
          <tr v-if="!items.length"><td colspan="7" class="text-center py-8 meta">Không có lượt đặt trước nào khớp bộ lọc.</td></tr>
        </tbody>
      </v-table></div>
      <div class="d-flex align-center justify-space-between pa-3"><span class="meta">{{ total }} lượt</span><v-pagination v-if="pages>1" v-model="page" :length="pages" density="compact" @update:model-value="load" /></div>
    </v-card>
    <v-dialog v-model="cancelDialog" max-width="500">
      <v-card><v-card-title>Hủy lượt đặt trước</v-card-title>
        <v-card-text><div class="mb-2">{{ toCancel?.StudentName }} — “{{ toCancel?.BookTitle }}”</div>
          <v-alert v-if="toCancel?.Status==='ReadyForPickup'" type="info" variant="tonal" class="mb-3">Bản sao đang giữ sẽ chuyển cho người tiếp theo trong hàng chờ hoặc về kệ.</v-alert>
          <v-textarea v-model="cancelReason" label="Lý do hủy (bắt buộc)" rows="3" /></v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="cancelDialog=false">Đóng</v-btn><v-btn color="error" :disabled="!cancelReason.trim()" :loading="busy" @click="confirmCancel">Xác nhận hủy</v-btn></v-card-actions></v-card>
    </v-dialog>
    <v-dialog v-model="pickupDialog" max-width="500">
      <v-card><v-card-title>Xác nhận lấy sách từ đặt trước?</v-card-title>
        <v-card-text>Hệ thống sẽ tạo phiếu mượn <strong>Đang mượn</strong> cho {{ toPickup?.StudentName }} — hạn trả theo LoanRule (14 ngày). Lượt đặt trước chuyển thành “Đã lấy sách”.</v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="pickupDialog=false">Đóng</v-btn><v-btn color="primary" :loading="busy" @click="confirmPickup">Xác nhận lấy sách</v-btn></v-card-actions></v-card>
    </v-dialog>
  </div>
</template>
<script setup>
import { ref, onMounted } from 'vue'
import { useRoute } from 'vue-router'
import { api, errMsg, fmtDate, fmtDateTime } from '../api/http'
import StatusChip from '../components/StatusChip.vue'
const route = useRoute()
const items = ref([]); const total = ref(0); const pages = ref(1); const page = ref(1)
const keyword = ref(''); const status = ref(route.query.status || ''); const statusFilter = ref(null)
const loading = ref(false); const busy = ref(false); const error = ref(''); const msg = ref('')
const cancelDialog = ref(false); const toCancel = ref(null); const cancelReason = ref('')
const pickupDialog = ref(false); const toPickup = ref(null)
const statuses = [
  { title: 'Đang chờ có sách', value: 'Waiting' }, { title: 'Đã có sách — chờ lấy', value: 'ReadyForPickup' },
  { title: 'Đã lấy sách', value: 'Fulfilled' }, { title: 'Đã hủy', value: 'Cancelled' }, { title: 'Đã hết hạn lấy', value: 'Expired' },
]
let timer; function debounced() { clearTimeout(timer); page.value = 1; timer = setTimeout(load, 400) }
async function load() {
  loading.value = true; error.value = ''
  try {
    const st = statusFilter.value || status.value || undefined
    const { data } = await api.get('/reservations', { params: { status: st, keyword: keyword.value || undefined, page: page.value, pageSize: 20 } })
    items.value = data.Items; total.value = data.TotalCount; pages.value = data.TotalPages
  } catch (e) { error.value = errMsg(e) } finally { loading.value = false }
}
function askCancel(r) { toCancel.value = r; cancelReason.value = ''; cancelDialog.value = true }
async function confirmCancel() { busy.value = true; try { await api.post(`/reservations/${toCancel.value.Id}/cancel`, { Reason: cancelReason.value.trim() }); msg.value = 'Đã hủy lượt đặt trước.'; cancelDialog.value = false; load() } catch (e) { error.value = errMsg(e) } finally { busy.value = false } }
function askPickup(r) { toPickup.value = r; pickupDialog.value = true }
async function confirmPickup() { busy.value = true; try { const { data } = await api.post(`/reservations/${toPickup.value.Id}/pickup`); msg.value = `Đã tạo phiếu ${data.LoanCode} — hạn trả ${fmtDate(data.DueDate)}.`; pickupDialog.value = false; load() } catch (e) { error.value = errMsg(e) } finally { busy.value = false } }
onMounted(load)
</script>
