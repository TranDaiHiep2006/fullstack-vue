<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div>
        <h1 class="page-title">Báo cáo thư viện</h1>
        <div class="meta">Số liệu thật từ cơ sở dữ liệu theo khoảng ngày đã chọn — khớp với danh sách phiếu/phạt và bảng điều khiển cùng bộ lọc.</div>
      </div>
      <v-btn variant="outlined" prepend-icon="mdi-printer-outline" @click="windowPrint">In trang này</v-btn>
    </div>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>

    <v-card elevation="0" class="pa-4 mb-4">
      <v-row dense>
        <v-col cols="6" md="3"><VnDateInput v-model="from" label="Từ ngày" /></v-col>
        <v-col cols="6" md="3"><VnDateInput v-model="to" label="Đến ngày" /></v-col>
        <v-col cols="12" md="3"><v-select v-model="categoryId" :items="cats" item-title="Name" item-value="Id" label="Danh mục (tồn kho)" clearable /></v-col>
        <v-col cols="12" md="3" class="d-flex align-center ga-2">
          <v-btn color="primary" prepend-icon="mdi-chart-bar" :loading="loading" @click="loadAll">Xem báo cáo</v-btn>
          <v-btn variant="text" @click="resetRange">Xóa khoảng ngày</v-btn>
        </v-col>
      </v-row>
    </v-card>

    <v-skeleton-loader v-if="loading" type="card@3" />
    <template v-else>
      <!-- Loans by month -->
      <v-card elevation="0" class="pa-5 mb-4">
        <div class="d-flex align-center justify-space-between flex-wrap ga-2 mb-3">
          <div class="section-title">Mượn sách theo tháng</div>
          <div class="d-flex ga-2">
            <v-btn size="small" variant="outlined" prepend-icon="mdi-file-excel-outline" @click="exportFile('/reports/loans/export', 'bao-cao-muon-theo-thang.xlsx')">Xuất Excel</v-btn>
            <v-btn size="small" variant="outlined" prepend-icon="mdi-file-delimited-outline" @click="exportFile('/reports/loans/export', 'bao-cao-muon-theo-thang.csv', 'csv')">Xuất CSV</v-btn>
          </div>
        </div>
        <div v-if="loansByMonth.length" class="bar-chart mb-4">
          <div v-for="m in loansByMonth" :key="m.Month" class="bar-row">
            <span class="bar-label">{{ m.Month }}</span>
            <div class="bar-track"><div class="bar-fill" :style="{ width: barWidth(m.Registrations) }" /></div>
            <span class="meta">{{ m.Registrations }} đăng ký • {{ m.Returns }} trả • {{ m.OverdueReturns }} trả quá hạn</span>
          </div>
        </div>
        <div class="overflow-x-auto"><v-table density="compact">
          <thead><tr><th>Tháng</th><th>Đăng ký</th><th>Duyệt</th><th>Lấy sách</th><th>Trả sách</th><th>Trả quá hạn</th></tr></thead>
          <tbody>
            <tr v-for="m in loansByMonth" :key="m.Month"><td class="mono">{{ m.Month }}</td><td>{{ m.Registrations }}</td><td>{{ m.Approvals }}</td><td>{{ m.Pickups }}</td><td>{{ m.Returns }}</td><td>{{ m.OverdueReturns }}</td></tr>
            <tr v-if="!loansByMonth.length"><td colspan="6" class="text-center py-6 meta">Không có dữ liệu mượn trong khoảng ngày đã chọn.</td></tr>
          </tbody>
        </v-table></div>
      </v-card>

      <v-row>
        <v-col cols="12" md="6">
          <v-card elevation="0" class="pa-5 mb-4">
            <div class="section-title mb-3">Phạt theo trạng thái &amp; loại khoản</div>
            <div class="d-flex ga-2 flex-wrap mb-3">
              <v-chip color="error" variant="tonal">Chưa đóng: {{ fines?.UnpaidCount ?? 0 }} khoản • {{ fmtMoney(fines?.UnpaidAmount || 0) }}</v-chip>
              <v-chip color="success" variant="tonal">Đã đóng: {{ fines?.PaidCount ?? 0 }} • {{ fmtMoney(fines?.PaidAmount || 0) }}</v-chip>
              <v-chip color="grey" variant="tonal">Đã miễn: {{ fines?.WaivedCount ?? 0 }} • {{ fmtMoney(fines?.WaivedAmount || 0) }}</v-chip>
            </div>
            <div class="meta mb-3">Bồi thường mất sách chưa đóng: {{ fines?.LostCount ?? 0 }} khoản • {{ fmtMoney(fines?.LostAmount || 0) }} · Hư hỏng: {{ fines?.DamagedCount ?? 0 }} • {{ fmtMoney(fines?.DamagedAmount || 0) }}</div>
            <div class="overflow-x-auto"><v-table density="compact">
              <thead><tr><th>Tháng</th><th>Trạng thái</th><th>Loại</th><th>Số khoản</th><th>Số tiền</th></tr></thead>
              <tbody>
                <tr v-for="(r, i) in fines?.ByMonth || []" :key="i"><td class="mono">{{ r.Month }}</td><td>{{ fineStatusLabel[r.Status] || r.Status }}</td><td>{{ chargeLabel(r.ChargeType) }}</td><td>{{ r.Count }}</td><td>{{ fmtMoney(r.Amount) }}</td></tr>
                <tr v-if="!(fines?.ByMonth || []).length"><td colspan="5" class="text-center py-6 meta">Không có khoản phạt nào trong khoảng ngày đã chọn.</td></tr>
              </tbody>
            </v-table></div>
            <div class="d-flex ga-2 mt-3">
              <v-btn size="small" variant="outlined" @click="exportFile('/reports/fines/export', 'bao-cao-phat.xlsx')">Xuất Excel</v-btn>
              <v-btn size="small" variant="outlined" @click="exportFile('/reports/fines/export', 'bao-cao-phat.csv', 'csv')">Xuất CSV</v-btn>
            </div>
          </v-card>
        </v-col>
        <v-col cols="12" md="6">
          <v-card elevation="0" class="pa-5 mb-4">
            <div class="section-title mb-3">Đặt trước</div>
            <v-table density="compact" class="no-min-table"><tbody>
              <tr><td class="meta">Đang chờ có sách</td><td class="font-weight-medium">{{ reservations?.Waiting ?? 0 }}</td></tr>
              <tr><td class="meta">Đã có sách chờ lấy</td><td class="font-weight-medium">{{ reservations?.ReadyForPickup ?? 0 }}</td></tr>
              <tr><td class="meta">Đã lấy sách (toàn thời gian)</td><td class="font-weight-medium">{{ reservations?.Fulfilled ?? 0 }}</td></tr>
              <tr><td class="meta">Đã hủy / Hết hạn lấy</td><td class="font-weight-medium">{{ reservations?.Cancelled ?? 0 }} / {{ reservations?.Expired ?? 0 }}</td></tr>
              <tr><td class="meta">Hoàn tất trong khoảng ngày</td><td class="font-weight-medium">{{ reservations?.FulfilledInPeriod ?? 0 }}</td></tr>
              <tr><td class="meta">Thời gian chờ trung bình đến khi lấy</td><td class="font-weight-medium">{{ reservations ? reservations.AvgWaitHours + ' giờ' : '—' }}</td></tr>
            </tbody></v-table>
          </v-card>
          <v-card elevation="0" class="pa-5">
            <div class="section-title mb-3">Sách mượn nhiều &amp; bạn đọc tích cực</div>
            <div class="font-weight-semibold mb-1">Đầu sách mượn nhiều nhất</div>
            <div v-for="(b, i) in topBooks" :key="b.BookId" class="meta">{{ i + 1 }}. {{ b.Title }} — {{ b.BorrowCount }} lượt lấy</div>
            <div v-if="!topBooks.length" class="meta">Chưa có dữ liệu.</div>
            <div class="font-weight-semibold mt-4 mb-1">Bạn đọc tích cực nhất</div>
            <div v-for="(r, i) in topReaders" :key="r.UserId" class="meta">{{ i + 1 }}. {{ r.FullName }} ({{ r.Username }}) — {{ r.LoanCount }} phiếu</div>
            <div v-if="!topReaders.length" class="meta">Chưa có dữ liệu.</div>
          </v-card>
        </v-col>
      </v-row>

      <!-- Overdue -->
      <v-card elevation="0" class="pa-5 mb-4">
        <div class="d-flex align-center justify-space-between flex-wrap ga-2 mb-3">
          <div class="section-title">Danh sách quá hạn hiện tại ({{ overdue.length }})</div>
          <div class="d-flex ga-2">
            <v-btn size="small" variant="outlined" @click="exportFile('/reports/overdue', 'bao-cao-qua-han.xlsx')">Xuất Excel</v-btn>
            <v-btn size="small" variant="outlined" @click="exportFile('/reports/overdue', 'bao-cao-qua-han.csv', 'csv')">Xuất CSV</v-btn>
          </div>
        </div>
        <div class="meta mb-2">Phạt dự kiến tính bằng đơn giá quá hạn hiện hành trong quy tắc mượn; phạt thật khi trả sẽ lưu đơn giá tại thời điểm trả.</div>
        <div class="overflow-x-auto"><v-table density="compact">
          <thead><tr><th>Mã phiếu</th><th>Sinh viên</th><th>Đầu sách</th><th>Bản sao</th><th>Hạn trả</th><th>Quá hạn</th><th>Phạt dự kiến</th></tr></thead>
          <tbody>
            <tr v-for="r in overdue" :key="r.LoanId"><td class="mono">{{ r.LoanCode }}</td><td><div>{{ r.StudentName }}</div><div class="meta mono">{{ r.StudentCode }}</div></td><td>{{ r.BookTitle }}</td><td class="mono">{{ r.CopyCode || '—' }}</td><td>{{ fmtDate(r.DueDate) }}</td><td>{{ r.OverdueDays }} ngày</td><td class="font-weight-medium">{{ fmtMoney(r.EstimatedFine) }}</td></tr>
            <tr v-if="!overdue.length"><td colspan="7" class="text-center py-6 meta">Không có phiếu quá hạn nào.</td></tr>
          </tbody>
        </v-table></div>
      </v-card>

      <!-- Inventory -->
      <v-card elevation="0" class="pa-5">
        <div class="d-flex align-center justify-space-between flex-wrap ga-2 mb-3">
          <div class="section-title">Tồn kho theo danh mục</div>
          <div class="d-flex ga-2">
            <v-btn size="small" variant="outlined" @click="exportFile('/reports/inventory/export', 'bao-cao-ton-kho.xlsx')">Xuất Excel</v-btn>
            <v-btn size="small" variant="outlined" @click="exportFile('/reports/inventory/export', 'bao-cao-ton-kho.csv', 'csv')">Xuất CSV</v-btn>
          </div>
        </div>
        <div class="meta mb-3">Tổng: {{ inventory?.TotalTitles ?? 0 }} đầu sách đang lưu hành • {{ inventory?.TotalCopies ?? 0 }} bản sao (còn kệ {{ inventory?.Available ?? 0 }}, đang mượn {{ inventory?.Borrowed ?? 0 }}, đặt trước {{ inventory?.Reserved ?? 0 }}, cần sửa {{ inventory?.Repair ?? 0 }}, mất {{ inventory?.Lost ?? 0 }}, hư {{ inventory?.Damaged ?? 0 }}, rút khỏi kệ {{ inventory?.Withdrawn ?? 0 }})</div>
        <div class="overflow-x-auto"><v-table density="compact">
          <thead><tr><th>Danh mục</th><th>Đầu sách</th><th>Bản sao</th><th>Còn kệ</th><th>Đang mượn</th><th>Đặt trước</th><th>Cần sửa</th><th>Mất</th><th>Hư hỏng</th><th>Rút kệ</th></tr></thead>
          <tbody>
            <tr v-for="r in inventory?.ByCategory || []" :key="r.CategoryId"><td>{{ r.CategoryName }}</td><td>{{ r.Titles }}</td><td>{{ r.TotalCopies }}</td><td>{{ r.Available }}</td><td>{{ r.Borrowed }}</td><td>{{ r.Reserved }}</td><td>{{ r.Repair }}</td><td>{{ r.Lost }}</td><td>{{ r.Damaged }}</td><td>{{ r.Withdrawn }}</td></tr>
            <tr v-if="!(inventory?.ByCategory || []).length"><td colspan="10" class="text-center py-6 meta">Không có dữ liệu tồn kho.</td></tr>
          </tbody>
        </v-table></div>
      </v-card>
    </template>
  </div>
</template>

<script setup>
import { ref, onMounted } from 'vue'
import { api, errMsg, fmtDate, fmtMoney, fineStatusLabel, downloadBlob, chargeTypeLabel } from '../api/http'
import VnDateInput from '../components/VnDateInput.vue'

const from = ref('')
const to = ref('')
const categoryId = ref(null)
const cats = ref([])
const loading = ref(false)
const error = ref('')
const loansByMonth = ref([])
const fines = ref(null)
const inventory = ref(null)
const overdue = ref([])
const topBooks = ref([])
const topReaders = ref([])
const reservations = ref(null)

function params() {
  const p = {}
  if (from.value) p.from = from.value
  if (to.value) p.to = to.value
  return p
}
function barWidth(v) {
  const max = Math.max(1, ...loansByMonth.value.map((m) => m.Registrations))
  return Math.max(2, Math.round((v / max) * 100)) + '%'
}
function chargeLabel(t) { return chargeTypeLabel(t) }
async function loadAll() {
  loading.value = true; error.value = ''
  try {
    const p = params()
    const [a, b, c, d, e, f, g] = await Promise.all([
      api.get('/reports/loans-by-month', { params: p }),
      api.get('/reports/fines', { params: p }),
      api.get('/reports/inventory', { params: { categoryId: categoryId.value || undefined } }),
      api.get('/reports/overdue'),
      api.get('/reports/top-books', { params: { ...p, take: 10 } }),
      api.get('/reports/top-readers', { params: { ...p, take: 10 } }),
      api.get('/reports/reservations', { params: p }),
    ])
    loansByMonth.value = a.data; fines.value = b.data; inventory.value = c.data
    overdue.value = d.data; topBooks.value = e.data; topReaders.value = f.data; reservations.value = g.data
  } catch (e) { error.value = errMsg(e) } finally { loading.value = false }
}
async function exportFile(path, name, format) {
  error.value = ''
  try {
    const p = { ...params(), format: format || 'xlsx' }
    if (path.includes('inventory')) p.categoryId = categoryId.value || undefined
    const r = await api.get(path, { params: p, responseType: 'blob' })
    downloadBlob(r.data, name)
  } catch (e) { error.value = errMsg(e) }
}
function resetRange() { from.value = ''; to.value = ''; loadAll() }
function windowPrint() { window.print() }
onMounted(async () => {
  try { cats.value = (await api.get('/categories')).data } catch { cats.value = [] }
  loadAll()
})
</script>
<style scoped>
.bar-row { display: flex; align-items: center; gap: 10px; margin-bottom: 6px; }
.bar-label { font-family: monospace; width: 72px; flex: none; }
.bar-track { flex: 1; height: 14px; background: #eef2f7; border-radius: 4px; overflow: hidden; }
.bar-fill { height: 100%; background: #14532d; }
@media print { .v-btn { display: none !important; } }
</style>
