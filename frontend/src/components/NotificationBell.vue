<template>
  <v-menu location="bottom end" :close-on-content-click="false">
    <template #activator="{ props }">
      <v-btn icon v-bind="props" aria-label="Thông báo">
        <v-badge :model-value="unread > 0" :content="unread" color="error">
          <v-icon>mdi-bell-outline</v-icon>
        </v-badge>
      </v-btn>
    </template>
    <v-card width="380" max-width="92vw">
      <v-card-title class="d-flex align-center justify-space-between">
        <span>Thông báo</span>
        <v-btn size="small" variant="text" @click="readAll">Đánh dấu đã đọc</v-btn>
      </v-card-title>
      <v-divider />
      <v-list v-if="items.length" density="compact" style="max-height:420px;overflow:auto">
        <v-list-item v-for="n in items" :key="n.Id" :class="{ unread: !n.IsRead }" @click="open(n)">
          <v-list-item-title class="font-weight-medium">{{ n.Title }}</v-list-item-title>
          <v-list-item-subtitle>{{ n.Message }}</v-list-item-subtitle>
          <div class="meta">{{ fmtDateTime(n.CreatedAt) }}</div>
        </v-list-item>
      </v-list>
      <div v-else class="pa-6 text-center meta">Chưa có thông báo nào.</div>
      <v-divider />
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" to="/notifications">Xem tất cả</v-btn>
      </v-card-actions>
    </v-card>
  </v-menu>
</template>

<script setup>
import { ref, onMounted, onUnmounted } from 'vue'
import { useRouter } from 'vue-router'
import { api, fmtDateTime } from '../api/http'

const router = useRouter()
const items = ref([])
const unread = ref(0)

async function load() {
  try {
    const { data } = await api.get('/notifications/my', { params: { page: 1, pageSize: 10 } })
    items.value = data.Items
    unread.value = data.Items.filter((n) => !n.IsRead).length
    const c = (await api.get('/notifications/my/unread-count')).data
    unread.value = c.count ?? c.Count ?? unread.value
  } catch { /* bỏ qua khi chưa đăng nhập */ }
}
async function open(n) {
  if (!n.IsRead) {
    try { await api.post(`/notifications/my/${n.Id}/read`); n.IsRead = true; unread.value = Math.max(0, unread.value - 1); window.dispatchEvent(new CustomEvent('notif-changed')) } catch { /* */ }
  }
  router.push('/notifications')
}
async function readAll() {
  try { await api.post('/notifications/my/read-all'); items.value.forEach((n) => (n.IsRead = true)); unread.value = 0; window.dispatchEvent(new CustomEvent('notif-changed')) } catch { /* */ }
}
function onChanged() { load() }
onMounted(() => { load(); window.addEventListener('notif-changed', onChanged) })
onUnmounted(() => window.removeEventListener('notif-changed', onChanged))
</script>

<style scoped>
.unread { background: #f0fdf4; }
</style>
