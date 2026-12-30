<template>
  <div>
    <h1 class="page-title mb-1">Bảng điều khiển</h1>
    <div class="meta mb-4">Số liệu thật từ cơ sở dữ liệu — chỉ Thủ thư/Quản trị</div>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-skeleton-loader v-if="loading" type="card" />
    <template v-else-if="d">
      <v-row>
        <v-col cols="6" md="3" v-for="c in cards" :key="c.t">
          <v-card elevation="0" class="pa-5" :to="c.to || undefined" hover>
            <div class="meta d-flex align-center ga-2"><v-icon :color="c.color">{{ c.icon }}</v-icon>{{ c.t }}</div>
            <div class="text-h5 font-weight-bold mt-2">{{ c.v }}</div>
            <div v-if="c.hint" class="meta mt-1">{{ c.hint }}</div>
          </v-card>
        </v-col>
      </v-row>

      <v-row class="mt-2">
        <v-col cols="12" md="6">
          <v-card elevation="0" class="pa-5">
            <div class="section-title mb-3">Việc cần xử lý ngay</div>
            <v-list density="compact">
              <v-list-item prepend-icon="mdi-clock-outline" title="Chờ duyệt đăng ký mượn" :to="{ path: '/staff/loans/pending' }" append-icon="mdi-chevron-right">
                <template #append><v-chip color="warning" variant="tonal">{{ d.PendingApprovals }}</v-chip></template>
              </v-list-item>
              <v-list-item prepend-icon="mdi-book-open-variant" title="Chờ lấy sách (48h sau duyệt)" :to="{ path: '/staff/loans/pending' }" append-icon="mdi-chevron-right">
                <template #append><v-chip color="info" variant="tonal">{{ d.ApprovedWaitingPickup }}</v-chip></template>
              </v-list-item>
              <v-list-item prepend-icon="mdi-alert" title="Phiếu quá hạn" :to="{ path: '/staff/loans', query: { status: 'Overdue' } }" append-icon="mdi-chevron-right">
                <template #append><v-chip color="error" variant="tonal">{{ d.OverdueLoans }}</v-chip></template>
              </v-list-item>
              <v-list-item prepend-icon="mdi-cash" title="Phạt chưa đóng" to="/staff/fines" append-icon="mdi-chevron-right">
                <template #append><v-chip color="error" variant="tonal">{{ d.UnpaidFines }} khoản • {{ fmtMoney(d.UnpaidFineAmount) }}</v-chip></template>
              </v-list-item>
              <v-list-item prepend-icon="mdi-barcode-scan" title="Xử lý trả sách hôm nay" to="/staff/returns" append-icon="mdi-chevron-right">
                <template #append><v-chip color="success" variant="tonal">{{ d.ReturnsToday }} lượt</v-chip></template>
              </v-list-item>
            </v-list>
          </v-card>
        </v-col>
        <v-col cols="12" md="6">
          <v-card elevation="0" class="pa-5">
            <div class="section-title mb-3">Quy tắc mượn hiện hành (LoanRule)</div>
            <v-table density="compact">
              <tbody>
                <tr><td class="meta">Số cuốn tối đa</td><td class="font-weight-medium">{{ rule.MaxBooks }} cuốn</td></tr>
                <tr><td class="meta">Hạn mượn</td><td class="font-weight-medium">{{ rule.LoanDays }} ngày</td></tr>
                <tr><td class="meta">Gia hạn</td><td class="font-weight-medium">{{ rule.MaxRenewals }} lần × +{{ rule.RenewalDays }} ngày</td></tr>
                <tr><td class="meta">Cửa sổ lấy sách</td><td class="font-weight-medium">{{ rule.PickupWindowHours }} giờ sau duyệt</td></tr>
                <tr><td class="meta">Phạt quá hạn</td><td class="font-weight-medium">{{ fmtMoney(rule.DailyFine) }} / ngày / cuốn</td></tr>
                <tr><td class="meta">Chặn mượn mới</td><td class="font-weight-medium">Khi quá hạn: {{ rule.BlockOnOverdue ? 'Có' : 'Không' }} • Phạt chưa đóng: {{ rule.BlockOnUnpaidFine ? 'Có' : 'Không' }}</td></tr>
              </tbody>
            </v-table>
            <div class="meta mt-2">Mọi ngưỡng đều đọc từ bảng LoanRule trong cơ sở dữ liệu.</div>
          </v-card>
        </v-col>
      </v-row>
    </template>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { api, errMsg, fmtMoney } from '../api/http'

const d = ref(null)
const rule = ref({ MaxBooks: 5, LoanDays: 14, RenewalDays: 7, MaxRenewals: 1, PickupWindowHours: 48, DailyFine: 5000, BlockOnOverdue: true, BlockOnUnpaidFine: true })
const loading = ref(true)
const error = ref('')

const cards = computed(() => (d.value ? [
  { t: 'Đầu sách', v: d.value.TotalTitles, icon: 'mdi-bookshelf', color: 'success' },
  { t: 'Bản sao vật lý', v: d.value.TotalCopies, icon: 'mdi-book-multiple', color: 'primary', hint: `${d.value.AvailableCopies} bản còn trên kệ` },
  { t: 'Đang mượn', v: d.value.ActiveLoans, icon: 'mdi-book-open', color: 'primary', to: '/staff/loans' },
  { t: 'Chờ duyệt', v: d.value.PendingApprovals, icon: 'mdi-clock-outline', color: 'warning', to: '/staff/loans/pending' },
  { t: 'Chờ lấy sách', v: d.value.ApprovedWaitingPickup, icon: 'mdi-book-clock-outline', color: 'info', to: '/staff/loans/pending' },
  { t: 'Quá hạn', v: d.value.OverdueLoans, icon: 'mdi-alert', color: 'error', to: '/staff/loans' },
  { t: 'Phạt chưa đóng', v: `${d.value.UnpaidFines} khoản`, icon: 'mdi-cash', color: 'error', hint: fmtMoney(d.value.UnpaidFineAmount), to: '/staff/fines' },
  { t: 'Trả sách hôm nay', v: d.value.ReturnsToday, icon: 'mdi-barcode-scan', color: 'success', to: '/staff/returns' },
] : []))

onMounted(async () => {
  try {
    d.value = (await api.get('/dashboard/summary')).data
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    loading.value = false
  }
})
</script>
