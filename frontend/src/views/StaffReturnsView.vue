<template>
  <div>
    <h1 class="page-title mb-1">Xử lý trả sách</h1>
    <div class="meta mb-4">Nhập mã phiếu mượn hoặc mã bản sao → xem trước chi tiết &amp; phạt → xác nhận trả</div>

    <v-alert v-if="success" type="success" variant="tonal" class="mb-4">{{ success }}</v-alert>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>

    <v-card elevation="0" class="pa-5 mb-4">
      <v-row dense>
        <v-col cols="12" md="4">
          <v-text-field v-model="loanCode" label="Mã phiếu mượn (VD: PM202612001)" class="mono" prepend-inner-icon="mdi-ticket-confirmation-outline" clearable />
        </v-col>
        <v-col cols="12" md="4">
          <v-text-field v-model="copyCode" label="Mã bản sao (thay thế)" class="mono" prepend-inner-icon="mdi-barcode-scan" clearable />
        </v-col>
        <v-col cols="12" md="4" class="d-flex align-center ga-2">
          <v-btn color="primary" prepend-icon="mdi-magnify" :loading="searching" @click="search">Tra cứu</v-btn>
          <v-btn variant="text" @click="reset">Xóa</v-btn>
        </v-col>
      </v-row>
      <div class="meta">Chỉ cần nhập một trong hai mã. Hệ thống tìm phiếu đang mượn (Borrowed) tương ứng.</div>
    </v-card>

    <v-skeleton-loader v-if="searching" type="card" />
    <v-card v-else-if="preview" elevation="0" class="pa-5">
      <div class="section-title mb-3">Xem trước khi xác nhận</div>
      <v-row dense>
        <v-col cols="12" md="6">
          <v-table density="compact">
            <tbody>
              <tr><td class="meta">Mã phiếu</td><td class="mono">{{ preview.LoanCode }}</td></tr>
              <tr><td class="meta">Sinh viên</td><td>{{ preview.StudentName }} ({{ preview.StudentCode }})</td></tr>
              <tr><td class="meta">Đầu sách</td><td>{{ preview.BookTitle }} — {{ preview.Author }}</td></tr>
              <tr><td class="meta">Bản sao</td><td class="mono">{{ preview.CopyCode }}</td></tr>
              <tr><td class="meta">Ngày mượn</td><td>{{ fmtDate(preview.BorrowDate) }}</td></tr>
              <tr><td class="meta">Hạn trả</td><td>{{ fmtDate(preview.DueDate) }}</td></tr>
            </tbody>
          </v-table>
        </v-col>
        <v-col cols="12" md="6">
          <v-card variant="outlined" class="pa-4">
            <div class="font-weight-bold mb-2">Biên lai phạt dự kiến</div>
            <div v-if="preview.OverdueDays > 0">
              <div>Quá hạn: <strong>{{ preview.OverdueDays }} ngày</strong></div>
              <div v-if="dailyFine == null" style="color:#b91c1c">Không tải được đơn giá phạt từ quy tắc mượn — hãy tải lại trang trước khi xác nhận.</div>
              <template v-else>
                <div>Đơn giá: {{ fmtMoney(dailyFine) }} / ngày</div>
                <div class="text-h6 font-weight-bold mt-2" style="color:#b91c1c">{{ fmtMoney(preview.OverdueDays * dailyFine) }}</div>
              </template>
              <div class="meta">Phạt sẽ ở trạng thái “Chưa đóng” — thu tại mục Quản lý phạt.</div>
            </div>
            <div v-else>
              <div class="text-success font-weight-bold">Trả đúng hạn — không phát sinh phạt.</div>
            </div>
          </v-card>
          <v-select v-model="outcome" :items="outcomes" label="Kết quả trả sách" class="mt-4" />
          <v-text-field v-if="outcome !== 'Normal'" v-model.number="compensation" label="Tiền bồi thường (VNĐ) — để trống sẽ lấy Giá thay thế của đầu sách nếu có" type="number" class="mt-2" />
          <v-alert v-if="outcome === 'Lost'" type="warning" variant="tonal" class="mt-2">Báo mất: phiếu chuyển “Đã báo mất”, bản sao thành Mất, sinh viên nhận thông báo và khoản bồi thường riêng (không dùng đơn giá phạt quá hạn).</v-alert>
          <v-alert v-if="outcome === 'Damaged'" type="warning" variant="tonal" class="mt-2">Hư hỏng: bản sao chuyển Hư hỏng, ghi tình trạng + bồi thường riêng. Phạt quá hạn (nếu có) vẫn tính riêng.</v-alert>
          <v-select v-model="condition" :items="conditions" label="Tình trạng sách khi trả" class="mt-4" />
          <v-textarea v-model="note" label="Ghi chú xử lý trả (tùy chọn)" rows="2" />
        </v-col>
      </v-row>
      <div class="d-flex ga-2 mt-4">
        <v-btn color="primary" prepend-icon="mdi-check" :loading="busy" @click="confirmReturn">Xác nhận trả sách</v-btn>
        <v-btn variant="text" @click="reset">Hủy</v-btn>
      </div>
    </v-card>

    <v-card v-else elevation="0" class="pa-8 text-center">
      <v-icon size="48" color="grey">mdi-barcode-scan</v-icon>
      <div class="section-title mt-3">Chưa tra cứu phiếu nào</div>
      <div class="meta">Nhập mã phiếu hoặc mã bản sao rồi bấm “Tra cứu”.</div>
    </v-card>
  </div>
</template>

<script setup>
import { ref, onMounted } from 'vue'
import { api, errMsg, fmtDate, fmtMoney, loanStatusLabel } from '../api/http'

const loanCode = ref('')
const copyCode = ref('')
const preview = ref(null)
const condition = ref('Tốt')
const note = ref('')
const searching = ref(false)
const busy = ref(false)
const error = ref('')
const success = ref('')
const conditions = ['Tốt', 'Hư hỏng nhẹ', 'Cần sửa chữa', 'Mất sách']
const dailyFine = ref(null)
const outcome = ref('Normal')
const compensation = ref(null)
const outcomes = [{title:'Trả bình thường',value:'Normal'},{title:'Sách hư hỏng',value:'Damaged'},{title:'Mất sách',value:'Lost'}]

function reset() {
  loanCode.value = ''
  copyCode.value = ''
  preview.value = null
  condition.value = 'Tốt'
  outcome.value = 'Normal'
  compensation.value = null
  note.value = ''
  error.value = ''
  success.value = ''
}

async function search() {
  error.value = ''
  success.value = ''
  preview.value = null
  if (!loanCode.value.trim() && !copyCode.value.trim()) {
    error.value = 'Hãy nhập mã phiếu mượn hoặc mã bản sao.'
    return
  }
  searching.value = true
  try {
    // Tra cứu qua danh sách phiếu nhân viên (fallback theo mã bản sao bằng cách lọc keyword).
    const code = loanCode.value.trim()
    if (code) {
      const { data } = await api.get('/loans', { params: { keyword: code, pageSize: 20 } })
      const found = data.Items.find((l) => l.LoanCode.toLowerCase() === code.toLowerCase())
      if (!found) { error.value = 'Không tìm thấy phiếu mượn với mã đã nhập.'; return }
      if (found.DisplayStatus !== 'Borrowed' && found.DisplayStatus !== 'Overdue') {
        error.value = `Phiếu ${found.LoanCode} đang ở trạng thái “${found.DisplayStatus}” — không xử lý trả được.`
        return
      }
      preview.value = found
    } else {
      const cc = copyCode.value.trim()
      const { data } = await api.get('/loans', { params: { keyword: cc, pageSize: 20 } })
      const found = data.Items.find((l) => (l.CopyCode || '').toLowerCase() === cc.toLowerCase() && (l.DisplayStatus === 'Borrowed' || l.DisplayStatus === 'Overdue'))
      if (!found) { error.value = 'Không tìm thấy phiếu đang mượn cho bản sao này.'; return }
      preview.value = found
    }
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    searching.value = false
  }
}

async function confirmReturn() {
  busy.value = true
  error.value = ''
  success.value = ''
  try {
    const { data } = await api.post('/loans/return', {
      LoanCode: preview.value.LoanCode,
      Condition: condition.value,
      Note: note.value || null,
      Outcome: outcome.value,
      CompensationAmount: outcome.value === 'Normal' ? null : (compensation.value || null),
    })
    success.value = `${data.Message} Phiếu ${data.Loan.LoanCode} — bản sao ${data.Loan.CopyCode} đã về trạng thái còn sách.`
    preview.value = null
    loanCode.value = ''
    copyCode.value = ''
    note.value = ''
    condition.value = 'Tốt'
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    busy.value = false
  }
}
onMounted(async () => { try { const r = (await api.get('/dashboard/loan-rule')).data; dailyFine.value = r.DailyFine } catch { dailyFine.value = null; error.value = 'Không tải được quy tắc mượn (đơn giá phạt) từ máy chủ. Phạt quá hạn dự kiến sẽ không hiển thị — máy chủ vẫn là nguồn sự thật khi xác nhận trả.' } })
</script>
