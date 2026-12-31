<template>
  <div>
    <h1 class="page-title mb-1">Bảng điều khiển vận hành</h1>
    <div class="meta mb-4">Ưu tiên việc cần xử lý ngay — số liệu thật từ cơ sở dữ liệu, bấm để mở danh sách đã lọc</div>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-skeleton-loader v-if="loading" type="card@3" />
    <template v-else-if="d">
      <div class="section-title mb-2">Việc khẩn cấp</div>
      <v-row class="mb-2">
        <v-col cols="12" sm="6" md="4">
          <v-card elevation="0" class="pa-4 urgent" @click="$router.push({ path: '/staff/loans', query: { status: 'Overdue' } })">
            <div class="d-flex align-center justify-space-between"><span class="font-weight-semibold"><v-icon color="error">mdi-alert</v-icon> Phiếu quá hạn</span><v-chip color="error" variant="tonal">{{ d.OverdueLoans }}</v-chip></div>
            <div class="meta mt-1">Cần nhắc trả sách và xử lý phạt. Bấm để xem danh sách quá hạn.</div>
          </v-card>
        </v-col>
        <v-col cols="12" sm="6" md="4">
          <v-card elevation="0" class="pa-4 urgent" @click="$router.push('/staff/fines')">
            <div class="d-flex align-center justify-space-between"><span class="font-weight-semibold"><v-icon color="error">mdi-cash</v-icon> Phạt chưa đóng</span><v-chip color="error" variant="tonal">{{ d.UnpaidFines }} khoản</v-chip></div>
            <div class="meta mt-1">Tổng {{ fmtMoney(d.UnpaidFineAmount) }} — mở Quản lý phạt để thu/miễn.</div>
          </v-card>
        </v-col>
        <v-col cols="12" sm="6" md="4">
          <v-card elevation="0" class="pa-4 urgent" @click="$router.push('/staff/reservations')">
            <div class="d-flex align-center justify-space-between"><span class="font-weight-semibold"><v-icon color="info">mdi-bookmark-multiple-outline</v-icon> Đặt trước chờ lấy</span><v-chip color="info" variant="tonal">{{ d.ReadyReservations || 0 }}</v-chip></div>
            <div class="meta mt-1">Lượt đặt trước đã có sách, chờ sinh viên đến lấy (có hạn lấy).</div>
          </v-card>
        </v-col>
      </v-row>
      <div class="section-title mb-2 mt-2">Hàng chờ xử lý</div>
      <v-row class="mb-2">
        <v-col cols="6" md="3">
          <v-card elevation="0" class="pa-4" :to="{ path: '/staff/loans/pending' }" hover>
            <div class="meta"><v-icon color="warning">mdi-clock-outline</v-icon> Chờ duyệt đăng ký</div>
            <div class="text-h5 font-weight-bold mt-1">{{ d.PendingApprovals }}</div>
          </v-card>
        </v-col>
        <v-col cols="6" md="3">
          <v-card elevation="0" class="pa-4" :to="{ path: '/staff/loans/pending', query: { tab: 'ApprovedWaitingPickup' } }" hover>
            <div class="meta"><v-icon color="info">mdi-book-clock-outline</v-icon> Chờ lấy sách</div>
            <div class="text-h5 font-weight-bold mt-1">{{ d.ApprovedWaitingPickup }}</div>
          </v-card>
        </v-col>
        <v-col cols="6" md="3">
          <v-card elevation="0" class="pa-4" :to="'/staff/reservations'" hover>
            <div class="meta"><v-icon color="warning">mdi-bookmark-outline</v-icon> Đặt trước đang chờ</div>
            <div class="text-h5 font-weight-bold mt-1">{{ d.WaitingReservations || 0 }}</div>
          </v-card>
        </v-col>
        <v-col cols="6" md="3">
          <v-card elevation="0" class="pa-4" :to="'/staff/returns'" hover>
            <div class="meta"><v-icon color="success">mdi-barcode-scan</v-icon> Đã trả hôm nay</div>
            <div class="text-h5 font-weight-bold mt-1">{{ d.ReturnsToday }}</div>
          </v-card>
        </v-col>
      </v-row>
      <v-row>
        <v-col cols="12" md="7">
          <v-card elevation="0" class="pa-5">
            <div class="section-title mb-3">Tình hình kho sách</div>
            <v-table density="compact" class="no-min-table">
              <tbody>
                <tr><td class="meta" style="width:45%">Đầu sách đang lưu hành</td><td class="font-weight-medium"><v-btn variant="text" size="small" to="/manage">{{ d.TotalTitles }} đầu sách</v-btn></td></tr>
                <tr><td class="meta">Bản sao vật lý</td><td class="font-weight-medium">{{ d.TotalCopies }} bản — {{ d.AvailableCopies }} bản còn trên kệ</td></tr>
                <tr><td class="meta">Đang mượn</td><td><v-btn variant="text" size="small" to="/staff/loans">{{ d.ActiveLoans }} phiếu</v-btn></td></tr>
                <tr><td class="meta">Tài khoản (tổng)</td><td class="font-weight-medium">{{ d.TotalAccounts ?? d.TotalUsers }} tài khoản — <v-btn variant="text" size="small" to="/staff/readers">quản lý bạn đọc</v-btn></td></tr>
                <tr><td class="meta">Bạn đọc đang hoạt động / Đã khóa</td><td class="font-weight-medium">{{ d.ActiveReaders ?? '—' }} đang hoạt động • {{ d.LockedAccounts ?? '—' }} đã khóa</td></tr>
                <tr><td class="meta">Đầu sách (tổng / đang lưu hành)</td><td class="font-weight-medium">{{ d.TotalTitlesAll ?? d.TotalTitles }} / {{ d.TotalTitles }}</td></tr>
              </tbody>
            </v-table>
          </v-card>
        </v-col>
        <v-col cols="12" md="5">
          <v-card elevation="0" class="pa-5">
            <div class="section-title mb-3">Quy tắc mượn hiện hành</div>
            <v-table density="compact" class="no-min-table">
              <tbody>
                <tr><td class="meta">Số cuốn tối đa</td><td class="font-weight-medium">{{ rule.MaxBooks }} cuốn</td></tr>
                <tr><td class="meta">Hạn mượn / Gia hạn</td><td class="font-weight-medium">{{ rule.LoanDays }} ngày · {{ rule.MaxRenewals }} lần +{{ rule.RenewalDays }} ngày</td></tr>
                <tr><td class="meta">Cửa sổ lấy sách</td><td class="font-weight-medium">{{ rule.PickupWindowHours }} giờ</td></tr>
                <tr><td class="meta">Phạt quá hạn</td><td class="font-weight-medium">{{ rule.DailyFine == null ? '—' : fmtMoney(rule.DailyFine) + ' / ngày / cuốn' }}</td></tr>
                <tr><td class="meta">Chặn mượn mới</td><td class="font-weight-medium">Quá hạn: {{ rule.BlockOnOverdue ? 'Có' : 'Không' }} · Phạt chưa đóng: {{ rule.BlockOnUnpaidFine ? 'Có' : 'Không' }}</td></tr>
              </tbody>
            </v-table>
            <div class="meta mt-2">Mọi ngưỡng đọc từ bảng LoanRule (API).<v-btn variant="text" size="small" to="/staff/settings">Mở cài đặt</v-btn></div>
            <v-btn v-if="auth.isAdmin" variant="outlined" size="small" prepend-icon="mdi-cog-outline" to="/staff/settings" class="mt-2">Sửa quy tắc mượn / dữ liệu demo</v-btn>
          </v-card>
        </v-col>
      </v-row>
    </template>
  </div>
</template>

<script setup>
import { ref, onMounted } from 'vue'
import { api, errMsg, fmtMoney } from '../api/http'
import { useAuth } from '../stores/auth'
const d = ref(null)
const rule = ref({ MaxBooks: '—', LoanDays: '—', MaxRenewals: '—', RenewalDays: '—', PickupWindowHours: '—', DailyFine: null, BlockOnOverdue: '—', BlockOnUnpaidFine: '—' })
const auth = useAuth()
const loading = ref(true)
const error = ref('')
onMounted(async () => {
  try {
    d.value = (await api.get('/dashboard/summary')).data
    try { rule.value = (await api.get('/dashboard/loan-rule')).data } catch { rule.value = { MaxBooks: '—', LoanDays: '—', MaxRenewals: '—', RenewalDays: '—', PickupWindowHours: '—', DailyFine: null, BlockOnOverdue: '—', BlockOnUnpaidFine: '—' }; error.value = 'Không tải được quy tắc mượn từ máy chủ.' }
  } catch (e) { error.value = errMsg(e) } finally { loading.value = false }
})
</script>
<style scoped>
.urgent { cursor: pointer; border-left: 4px solid #dc2626 !important; }
.urgent:hover { background: #fef2f2; }
</style>
