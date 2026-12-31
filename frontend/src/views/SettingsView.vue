<template>
  <div>
    <h1 class="page-title mb-1">Cài đặt thư viện</h1>
    <div class="meta mb-4">Quy tắc mượn chỉ Quản trị sửa được; thủ thư xem chỉ đọc (đọc từ API). Thay đổi chỉ áp dụng cho nghiệp vụ mới — phiếu và phạt cũ giữ nguyên hạn/đơn giá đã lưu.</div>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-alert v-if="msg" type="success" variant="tonal" class="mb-4">{{ msg }}</v-alert>

    <v-card elevation="0" class="pa-5 mb-4">
      <div class="section-title mb-3">Quy tắc mượn (LoanRule)</div>
      <v-skeleton-loader v-if="loadingRule" type="card" />
      <template v-else-if="form">
        <v-row dense>
          <v-col cols="6" md="3"><v-text-field v-model.number="form.MaxBooks" label="Số cuốn tối đa" type="number" :disabled="!auth.isAdmin" /></v-col>
          <v-col cols="6" md="3"><v-text-field v-model.number="form.LoanDays" label="Hạn mượn (ngày)" type="number" :disabled="!auth.isAdmin" /></v-col>
          <v-col cols="6" md="3"><v-text-field v-model.number="form.RenewalDays" label="Gia hạn thêm (ngày)" type="number" :disabled="!auth.isAdmin" /></v-col>
          <v-col cols="6" md="3"><v-text-field v-model.number="form.MaxRenewals" label="Số lần gia hạn tối đa" type="number" :disabled="!auth.isAdmin" /></v-col>
          <v-col cols="6" md="3"><v-text-field v-model.number="form.PickupWindowHours" label="Cửa sổ lấy sách (giờ)" type="number" :disabled="!auth.isAdmin" /></v-col>
          <v-col cols="6" md="3"><v-text-field v-model.number="form.DailyFine" label="Đơn giá phạt quá hạn (VNĐ/ngày)" type="number" :disabled="!auth.isAdmin" /></v-col>
          <v-col cols="6" md="3"><v-checkbox v-model="form.BlockOnOverdue" label="Chặn mượn khi quá hạn" :disabled="!auth.isAdmin" density="compact" /></v-col>
          <v-col cols="6" md="3"><v-checkbox v-model="form.BlockOnUnpaidFine" label="Chặn mượn khi phạt chưa đóng" :disabled="!auth.isAdmin" density="compact" /></v-col>
        </v-row>
        <div v-if="auth.isAdmin" class="d-flex ga-2 mt-2">
          <v-btn color="primary" prepend-icon="mdi-content-save-outline" :loading="saving" @click="saveRule">Lưu quy tắc</v-btn>
          <v-btn variant="text" @click="loadRule">Đặt lại theo máy chủ</v-btn>
        </div>
        <div v-else class="meta mt-2">Tài khoản thủ thư chỉ xem — đăng nhập Quản trị để sửa quy tắc.</div>
      </template>
    </v-card>

    <v-card v-if="auth.isAdmin" elevation="0" class="pa-5 mb-4">
      <div class="section-title mb-2">Dữ liệu demo — đếm thống nhất</div>
      <div class="meta mb-3">Định nghĩa: “Tổng đầu sách” = mọi đầu sách trong DB; “Đang lưu hành” = đầu sách chưa bị ngừng hiển thị; “Tổng tài khoản” = mọi tài khoản; “Bạn đọc đang hoạt động” = sinh viên chưa khóa; “Đã khóa” = tài khoản IsActive = false. Bảng điều khiển, danh mục và bạn đọc dùng cùng các định nghĩa này.</div>
      <v-btn size="small" variant="outlined" prepend-icon="mdi-refresh" :loading="loadingSnap" @click="loadSnapshot">Tải lại số đếm hiện tại</v-btn>
      <v-table v-if="snapshot" density="compact" class="mt-3 no-min-table"><tbody>
        <tr><td class="meta" style="width:45%">Đầu sách (tổng / đang lưu hành)</td><td class="font-weight-medium">{{ snapshot.TotalTitles }} / {{ snapshot.ActiveTitles }}</td></tr>
        <tr><td class="meta">Bản sao (tổng / còn trên kệ)</td><td class="font-weight-medium">{{ snapshot.TotalCopies }} / {{ snapshot.AvailableCopies }}</td></tr>
        <tr><td class="meta">Tài khoản (tổng / bạn đọc đang hoạt động / đã khóa)</td><td class="font-weight-medium">{{ snapshot.TotalAccounts }} / {{ snapshot.ActiveReaders }} / {{ snapshot.LockedAccounts }}</td></tr>
        <tr><td class="meta">Phiếu đang mượn / chờ duyệt / chờ lấy / quá hạn dẫn xuất</td><td class="font-weight-medium">{{ snapshot.ActiveLoans }} / {{ snapshot.PendingApprovals }} / {{ snapshot.WaitingPickup }} / {{ snapshot.OverdueLoans }}</td></tr>
        <tr><td class="meta">Đặt trước đang chờ / đã có sách chờ lấy</td><td class="font-weight-medium">{{ snapshot.WaitingReservations }} / {{ snapshot.ReadyReservations }}</td></tr>
      </tbody></v-table>

      <v-divider class="my-4" />
      <div class="section-title mb-2">Dọn dữ liệu kiểm thử (smoke)</div>
      <div class="meta mb-3">Chỉ xóa bản ghi đánh dấu rõ “P3 Smoke / P3 Reader / P3 Renew” và bản ghi con của chúng. Không xóa dữ liệu seed thật. Chỉ chạy ở Development, cần nhập đúng mã xác nhận.</div>
      <v-row dense>
        <v-col cols="12" md="6"><v-text-field v-model="cleanupText" label="Nhập CLEAN_SMOKE_DATA để xác nhận" class="mono" /></v-col>
        <v-col cols="6" md="3"><v-btn color="warning" variant="tonal" prepend-icon="mdi-broom" :disabled="cleanupText !== 'CLEAN_SMOKE_DATA'" :loading="busyCleanup" @click="confirmCleanup">Dọn dữ liệu smoke</v-btn></v-col>
      </v-row>
      <div v-if="cleanupResult" class="meta mt-2">
        Trước: {{ cleanupResult.Before.TotalTitles }} đầu sách, {{ cleanupResult.Before.TotalAccounts }} tài khoản → Sau: {{ cleanupResult.After.TotalTitles }} đầu sách, {{ cleanupResult.After.TotalAccounts }} tài khoản.
        Đã xóa {{ cleanupResult.RemovedBooks }} đầu sách, {{ cleanupResult.RemovedCopies }} bản sao, {{ cleanupResult.RemovedUsers }} tài khoản, {{ cleanupResult.RemovedLoans }} phiếu, {{ cleanupResult.RemovedReservations }} đặt trước, {{ cleanupResult.RemovedFines }} khoản phạt.
        <div v-if="cleanupResult.RemovedBookTitles?.length">Đầu sách: {{ cleanupResult.RemovedBookTitles.join('; ') }}</div>
        <div v-if="cleanupResult.RemovedUsernames?.length">Tài khoản: {{ cleanupResult.RemovedUsernames.join('; ') }}</div>
      </div>

      <v-divider class="my-4" />
      <div class="section-title mb-2" style="color:#b91c1c">Đặt lại toàn bộ dữ liệu demo</div>
      <v-alert type="warning" variant="tonal" class="mb-3">Cảnh báo: thao tác này xóa TOÀN BỘ dữ liệu nghiệp vụ hiện tại (sách, phiếu, phạt, tài khoản tự tạo) rồi seed lại bộ demo gốc. Chỉ dùng cho máy Development trước khi chụp ảnh/chấm bài. Tài khoản seed gốc vẫn đăng nhập được sau khi đặt lại.</v-alert>
      <v-row dense>
        <v-col cols="12" md="6"><v-text-field v-model="resetText" label="Nhập RESET_DEMO_DATA để xác nhận" class="mono" /></v-col>
        <v-col cols="6" md="3"><v-btn color="error" variant="tonal" prepend-icon="mdi-alert-outline" :disabled="resetText !== 'RESET_DEMO_DATA'" :loading="busyReset" @click="confirmReset">Đặt lại dữ liệu demo</v-btn></v-col>
      </v-row>
    </v-card>
  </div>
</template>

<script setup>
import { ref, onMounted } from 'vue'
import { api, errMsg } from '../api/http'
import { useAuth } from '../stores/auth'

const auth = useAuth()
const form = ref(null)
const loadingRule = ref(true)
const saving = ref(false)
const error = ref('')
const msg = ref('')
const snapshot = ref(null)
const loadingSnap = ref(false)
const cleanupText = ref('')
const resetText = ref('')
const busyCleanup = ref(false)
const busyReset = ref(false)
const cleanupResult = ref(null)

async function loadRule() {
  loadingRule.value = true; error.value = ''
  try {
    const path = auth.isAdmin ? '/admin/loan-rule' : '/dashboard/loan-rule'
    const r = (await api.get(path)).data
    form.value = { ...r }
  } catch (e) { error.value = errMsg(e) } finally { loadingRule.value = false }
}
async function saveRule() {
  saving.value = true; error.value = ''; msg.value = ''
  try {
    form.value = (await api.put('/admin/loan-rule', form.value)).data
    msg.value = 'Đã lưu quy tắc mượn. Áp dụng cho đăng ký/duyệt/lấy/gia hạn/phạt mới từ bây giờ.'
  } catch (e) { error.value = errMsg(e) } finally { saving.value = false }
}
async function loadSnapshot() {
  loadingSnap.value = true; error.value = ''
  try { snapshot.value = (await api.get('/admin/demo/snapshot')).data }
  catch (e) { error.value = errMsg(e) } finally { loadingSnap.value = false }
}
async function confirmCleanup() {
  busyCleanup.value = true; error.value = ''; msg.value = ''
  try {
    cleanupResult.value = (await api.post('/admin/demo/cleanup-smoke', { Confirmation: cleanupText.value })).data
    snapshot.value = cleanupResult.value.After
    msg.value = 'Đã dọn dữ liệu smoke đã đánh dấu. Dữ liệu seed thật được giữ nguyên.'
    cleanupText.value = ''
  } catch (e) { error.value = errMsg(e) } finally { busyCleanup.value = false }
}
async function confirmReset() {
  busyReset.value = true; error.value = ''; msg.value = ''
  try {
    const r = (await api.post('/admin/demo/reset', { Confirmation: resetText.value })).data
    snapshot.value = r.After
    msg.value = 'Đã đặt lại dữ liệu demo từ bộ seed gốc.'
    resetText.value = ''
  } catch (e) { error.value = errMsg(e) } finally { busyReset.value = false }
}
onMounted(async () => { await loadRule(); if (auth.isAdmin) loadSnapshot() })
</script>
