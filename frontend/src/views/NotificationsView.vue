<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div>
        <h1 class="page-title">Thông báo của tôi</h1>
        <div class="meta">{{ unread }} chưa đọc • {{ total }} thông báo</div>
      </div>
      <v-btn color="primary" variant="outlined" prepend-icon="mdi-check-all" :loading="busy" @click="readAll">Đánh dấu tất cả đã đọc</v-btn>
    </div>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-skeleton-loader v-if="loading" type="list-item-three-line@6" />
    <v-card v-else elevation="0">
      <v-list lines="three">
        <template v-for="(n, i) in items" :key="n.Id">
          <v-list-item :class="{ 'unread': !n.IsRead }" @click="markRead(n)">
            <template #prepend>
              <v-avatar :color="n.IsRead ? 'grey-lighten-2' : 'primary'" size="36">
                <v-icon color="white" size="18">{{ iconFor(n.Type) }}</v-icon>
              </v-avatar>
            </template>
            <v-list-item-title class="font-weight-medium">{{ n.Title }}</v-list-item-title>
            <v-list-item-subtitle>{{ n.Message }}</v-list-item-subtitle>
            <div class="meta mt-1">{{ fmtDateTime(n.CreatedAt) }}<span v-if="!n.IsRead" class="ml-2" style="color:#14532d;font-weight:600">• Chưa đọc — bấm để đánh dấu đã đọc</span></div>
          </v-list-item>
          <v-divider v-if="i < items.length - 1" />
        </template>
      </v-list>
      <div v-if="!items.length" class="pa-8 text-center meta">Chưa có thông báo nào. Thông báo duyệt/từ chối/gia hạn/trả sách/phạt sẽ xuất hiện tại đây.</div>
      <div class="d-flex align-center justify-space-between pa-3">
        <span class="meta">{{ total }} thông báo</span>
        <v-pagination v-if="pages > 1" v-model="page" :length="pages" density="compact" @update:model-value="load" />
      </div>
    </v-card>
  </div>
</template>

<script setup>
import { ref, onMounted } from 'vue'
import { api, errMsg, fmtDateTime } from '../api/http'

const items = ref([])
const total = ref(0)
const pages = ref(1)
const page = ref(1)
const unread = ref(0)
const loading = ref(false)
const busy = ref(false)
const error = ref('')

function iconFor(type) {
  const map = {
    LoanApproved: 'mdi-check-circle',
    LoanRejected: 'mdi-close-circle',
    LoanPickedUp: 'mdi-book-open-variant',
    LoanRenewed: 'mdi-refresh',
    LoanReturned: 'mdi-keyboard-return',
    LoanReturnedWithFine: 'mdi-alert',
    FinePaid: 'mdi-cash-check',
    FineWaived: 'mdi-heart-off',
    PickupExpired: 'mdi-clock-alert-outline',
    LoanRegistered: 'mdi-book-plus',
    LoanCancelled: 'mdi-cancel',
  }
  return map[type] || 'mdi-bell-outline'
}

async function load() {
  loading.value = true
  error.value = ''
  try {
    const { data } = await api.get('/notifications/my', { params: { page: page.value, pageSize: 30 } })
    items.value = data.Items
    total.value = data.TotalCount
    pages.value = data.TotalPages
    unread.value = items.value.filter((n) => !n.IsRead).length
    try {
      const c = (await api.get('/notifications/my/unread-count')).data
      unread.value = c.count ?? c.Count ?? unread.value
    } catch { /* giữ số trang */ }
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    loading.value = false
  }
}

async function markRead(n) {
  if (n.IsRead) return
  try {
    await api.post(`/notifications/my/${n.Id}/read`)
    n.IsRead = true
    unread.value = Math.max(0, unread.value - 1)
    window.dispatchEvent(new CustomEvent('notif-changed'))
  } catch (e) {
    error.value = errMsg(e)
  }
}

async function readAll() {
  busy.value = true
  try {
    await api.post('/notifications/my/read-all')
    items.value.forEach((n) => (n.IsRead = true))
    unread.value = 0
    window.dispatchEvent(new CustomEvent('notif-changed'))
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.unread { background: #f0fdf4; }
</style>
