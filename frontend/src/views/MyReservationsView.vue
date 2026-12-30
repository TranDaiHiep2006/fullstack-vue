<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div><h1 class="page-title">Đặt trước của tôi</h1><div class="meta">{{ total }} lượt — chỉ tài khoản của bạn</div></div>
      <v-btn variant="outlined" prepend-icon="mdi-magnify" to="/catalog">Tìm thêm sách</v-btn>
    </div>
    <v-alert v-if="msg" type="success" variant="tonal" class="mb-4">{{ msg }}</v-alert>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-tabs v-model="tab" color="primary" class="mb-4" @update:model-value="() => { page = 1; load() }">
      <v-tab value="">Tất cả</v-tab><v-tab value="Waiting">Đang chờ có sách</v-tab><v-tab value="ReadyForPickup">Đã có sách — chờ lấy</v-tab><v-tab value="done">Đã kết thúc</v-tab>
    </v-tabs>
    <v-skeleton-loader v-if="loading" type="table" />
    <v-card v-else elevation="0">
      <div class="overflow-x-auto"><v-table density="compact">
        <thead><tr><th>Đầu sách</th><th>Vị trí hàng chờ</th><th>Ngày đặt</th><th>Hạn lấy sách</th><th>Trạng thái</th><th class="text-right">Thao tác</th></tr></thead>
        <tbody>
          <tr v-for="r in items" :key="r.Id">
            <td><div class="font-weight-medium">{{ r.BookTitle }}</div><div class="meta">{{ r.Author }}<span v-if="r.CopyCode"> • Bản sao <span class="mono">{{ r.CopyCode }}</span></span></div><div v-if="r.Reason && (r.Status==='Cancelled'||r.Status==='Expired')" class="meta">{{ r.Reason }}</div></td>
            <td><span v-if="r.QueuePosition">{{ r.QueuePosition }} / {{ r.QueueLength }}</span><span v-else>—</span></td>
            <td>{{ fmtDate(r.CreatedAt) }}</td>
            <td><span v-if="r.PickupDeadline">{{ fmtDateTime(r.PickupDeadline) }}</span><span v-else>—</span></td>
            <td><StatusChip :status="r.Status" /></td>
            <td class="text-right text-nowrap">
              <v-btn v-if="r.Status==='Waiting'||r.Status==='ReadyForPickup'" size="small" variant="text" color="error" prepend-icon="mdi-cancel" @click="askCancel(r)">Hủy đặt trước</v-btn>
              <v-btn v-if="r.BookId" size="small" variant="text" :to="'/books/'+r.BookId">Chi tiết sách</v-btn>
            </td>
          </tr>
          <tr v-if="!items.length"><td colspan="6" class="text-center py-8 meta">Chưa có lượt đặt trước nào ở mục này. Khi sách hết, hãy đặt trước ở trang chi tiết sách.</td></tr>
        </tbody>
      </v-table></div>
      <div class="d-flex align-center justify-space-between pa-3"><span class="meta">{{ total }} lượt</span><v-pagination v-if="pages>1" v-model="page" :length="pages" density="compact" @update:model-value="load" /></div>
    </v-card>
    <v-dialog v-model="cancelDialog" max-width="460">
      <v-card><v-card-title>Hủy lượt đặt trước?</v-card-title>
        <v-card-text>Lượt đặt trước “{{ toCancel?.BookTitle }}” sẽ bị hủy.{{ toCancel?.Status==='ReadyForPickup' ? ' Bản sao đang giữ sẽ được chuyển cho bạn đọc tiếp theo trong hàng chờ hoặc về kệ.' : '' }}</v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="cancelDialog=false">Đóng</v-btn><v-btn color="error" :loading="busy" @click="confirmCancel">Xác nhận hủy</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
<script setup>
import { ref, onMounted } from 'vue'
import { api, errMsg, fmtDate, fmtDateTime } from '../api/http'
import StatusChip from '../components/StatusChip.vue'
const items = ref([]); const total = ref(0); const pages = ref(1); const page = ref(1); const tab = ref('')
const loading = ref(false); const busy = ref(false); const error = ref(''); const msg = ref('')
const cancelDialog = ref(false); const toCancel = ref(null)
async function load() {
  loading.value = true; error.value = ''
  try {
    if (tab.value === 'done') {
      const [a, b, c] = await Promise.all([
        api.get('/reservations/my', { params: { status: 'Fulfilled', page: page.value, pageSize: 20 } }),
        api.get('/reservations/my', { params: { status: 'Cancelled', page: page.value, pageSize: 20 } }),
        api.get('/reservations/my', { params: { status: 'Expired', page: page.value, pageSize: 20 } }),
      ])
      items.value = [...a.data.Items, ...b.data.Items, ...c.data.Items].slice(0, 20)
      total.value = a.data.TotalCount + b.data.TotalCount + c.data.TotalCount
      pages.value = Math.max(1, Math.ceil(total.value / 20))
    } else {
      const { data } = await api.get('/reservations/my', { params: { status: tab.value || undefined, page: page.value, pageSize: 20 } })
      items.value = data.Items; total.value = data.TotalCount; pages.value = data.TotalPages
    }
  } catch (e) { error.value = errMsg(e) } finally { loading.value = false }
}
function askCancel(r) { toCancel.value = r; cancelDialog.value = true }
async function confirmCancel() {
  busy.value = true
  try { await api.post(`/reservations/my/${toCancel.value.Id}/cancel`); msg.value = 'Đã hủy lượt đặt trước.'; cancelDialog.value = false; load() }
  catch (e) { error.value = errMsg(e) } finally { busy.value = false }
}
onMounted(load)
</script>
