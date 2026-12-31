<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div>
        <h1 class="page-title">Nhật ký kiểm toán</h1>
        <div class="meta">Mọi sự kiện nghiệp vụ quan trọng (mượn/trả, import, báo cáo xuất file, mất/hư sách, đổi quy tắc, dọn demo). Không hiển thị mật khẩu/token.</div>
      </div>
      <div class="d-flex ga-2">
        <v-btn size="small" variant="outlined" prepend-icon="mdi-file-excel-outline" @click="exportAudit('xlsx')">Xuất Excel</v-btn>
        <v-btn size="small" variant="outlined" prepend-icon="mdi-file-delimited-outline" @click="exportAudit('csv')">Xuất CSV</v-btn>
      </div>
    </div>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>

    <v-card elevation="0" class="pa-4 mb-4">
      <v-row dense>
        <v-col cols="12" md="3"><v-text-field v-model="keyword" label="Tìm nội dung / hành động" prepend-inner-icon="mdi-magnify" clearable @update:model-value="debounced" /></v-col>
        <v-col cols="6" md="2"><v-select v-model="action" :items="actions" label="Hành động" clearable @update:model-value="() => { page = 1; load() }" /></v-col>
        <v-col cols="6" md="2"><v-select v-model="entityType" :items="entities" label="Đối tượng" clearable @update:model-value="() => { page = 1; load() }" /></v-col>
        <v-col cols="6" md="2"><VnDateInput v-model="from" label="Từ ngày" @update:model-value="() => { page = 1; load() }" /></v-col>
        <v-col cols="6" md="2"><VnDateInput v-model="to" label="Đến ngày" @update:model-value="() => { page = 1; load() }" /></v-col>
        <v-col cols="12" md="1" class="d-flex align-center"><v-btn variant="text" @click="resetFilters">Xóa lọc</v-btn></v-col>
      </v-row>
    </v-card>

    <v-skeleton-loader v-if="loading" type="table" />
    <v-card v-else elevation="0">
      <div class="overflow-x-auto"><v-table density="compact">
        <thead><tr><th>Thời gian</th><th>Người thực hiện</th><th>Hành động</th><th>Đối tượng</th><th>Nội dung</th></tr></thead>
        <tbody>
          <tr v-for="a in items" :key="a.Id">
            <td class="text-nowrap">{{ fmtDateTime(a.CreatedAt) }}</td>
            <td>{{ a.ActorName }}</td>
            <td><v-chip size="small" variant="tonal" color="primary" class="mono">{{ a.Action }}</v-chip></td>
            <td class="mono">{{ a.EntityType }}<span v-if="a.EntityId"> #{{ a.EntityId }}</span></td>
            <td style="min-width:260px">{{ a.Summary || '—' }}</td>
          </tr>
          <tr v-if="!items.length"><td colspan="5" class="text-center py-8 meta">Không có nhật ký nào khớp bộ lọc.</td></tr>
        </tbody>
      </v-table></div>
      <div class="d-flex align-center justify-space-between pa-3">
        <span class="meta">{{ total }} bản ghi</span>
        <v-pagination v-if="pages > 1" v-model="page" :length="pages" density="compact" @update:model-value="load" />
      </div>
    </v-card>
  </div>
</template>

<script setup>
import { ref, onMounted } from 'vue'
import { api, errMsg, fmtDateTime, downloadBlob } from '../api/http'
import VnDateInput from '../components/VnDateInput.vue'

const items = ref([])
const total = ref(0)
const pages = ref(1)
const page = ref(1)
const keyword = ref('')
const action = ref(null)
const entityType = ref(null)
const from = ref('')
const to = ref('')
const loading = ref(false)
const error = ref('')
const actions = ['BookImport', 'ReportExport', 'BookLost', 'BookDamaged', 'LoanRuleUpdated', 'DemoSmokeCleanup', 'DemoReset', 'LoanReturned', 'LoanApproved', 'FinePaid', 'FineWaived', 'UserCreated', 'PasswordReset'].map((v) => ({ title: v, value: v }))
const entities = ['Book', 'Loan', 'Fine', 'User', 'Report', 'LoanRule', 'System', 'Reservation', 'BookCopy'].map((v) => ({ title: v, value: v }))
let timer
function debounced() { clearTimeout(timer); page.value = 1; timer = setTimeout(load, 400) }
async function load() {
  loading.value = true; error.value = ''
  try {
    const params = { page: page.value, pageSize: 20, keyword: keyword.value || undefined, action: action.value || undefined, entityType: entityType.value || undefined, from: from.value || undefined, to: to.value || undefined }
    const { data } = await api.get('/audit-logs', { params })
    items.value = data.Items; total.value = data.TotalCount; pages.value = data.TotalPages
  } catch (e) { error.value = errMsg(e) } finally { loading.value = false }
}
function resetFilters() { keyword.value = ''; action.value = null; entityType.value = null; from.value = ''; to.value = ''; page.value = 1; load() }
async function exportAudit(format) {
  error.value = ''
  try {
    const r = await api.get('/audit-logs/export', { params: { format }, responseType: 'blob' })
    downloadBlob(r.data, format === 'csv' ? 'nhat-ky-kiem-toan.csv' : 'nhat-ky-kiem-toan.xlsx')
  } catch (e) { error.value = errMsg(e) }
}
onMounted(load)
</script>
