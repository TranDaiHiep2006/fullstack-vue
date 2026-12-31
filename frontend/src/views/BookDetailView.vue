<template>
  <div>
    <v-btn variant="text" prepend-icon="mdi-arrow-left" @click="$router.back()">Quay lại</v-btn>
    <v-alert v-if="error" type="error" variant="tonal" class="my-4">{{ error }}</v-alert>
    <v-skeleton-loader v-if="loading" type="card" />

    <template v-else-if="book">
      <v-card elevation="0" class="pa-6">
        <v-row>
          <v-col cols="12" md="3" class="d-flex justify-center">
            <BookCover :book="book" :size="128" />
          </v-col>
          <v-col cols="12" md="9">
            <h1 class="page-title">{{ book.Title }}</h1>
            <div class="meta mb-3">{{ book.Author }}</div>
            <v-row dense>
              <v-col cols="6" md="3" v-for="f in fields" :key="f.k">
                <div class="meta">{{ f.k }}</div>
                <div class="font-weight-medium">{{ f.v }}</div>
              </v-col>
            </v-row>
            <v-chip :color="book.AvailableCopies > 0 ? 'success' : 'error'" variant="tonal" class="mt-3">
              {{ book.AvailableCopies > 0 ? `Còn ${book.AvailableCopies} bản` : 'Hết sách — chờ trả về' }}
            </v-chip>
            <p class="mt-4" style="line-height: 1.7">{{ book.Description || 'Chưa có mô tả.' }}</p>

            <!-- P2: Đăng ký mượn + kiểm tra đủ điều kiện -->
            <template v-if="!auth.isStaff">
              <v-card v-if="eligibility" variant="outlined" class="mt-4 pa-4 elig-card">
                <div class="d-flex align-center ga-2 mb-2">
                  <v-icon :color="eligibility.Eligible ? 'success' : 'error'">{{ eligibility.Eligible ? 'mdi-check-circle-outline' : 'mdi-alert-circle-outline' }}</v-icon>
                  <span class="font-weight-semibold">{{ eligibility.Eligible ? 'Đủ điều kiện đăng ký mượn' : 'Chưa đủ điều kiện — cần xử lý các mục dưới' }}</span>
                </div>
                <ul class="elig-list">
                  <li v-for="c in eligibility.Checks" :key="c.Code">
                    <v-icon size="16" :color="c.Passed ? 'success' : 'error'">{{ c.Passed ? 'mdi-check-circle' : 'mdi-close-circle' }}</v-icon>
                    <span>{{ c.Label }}</span><span v-if="!c.Passed && c.Detail" class="elig-fail"> — {{ c.Detail }}</span>
                  </li>
                </ul>
              </v-card>
              <v-alert v-if="success" type="success" variant="tonal" class="mt-4">
                {{ success }}
                <v-btn variant="text" size="small" to="/my-loans" class="ml-2">Xem phiếu mượn của tôi</v-btn>
              </v-alert>
              <v-alert v-if="registerError" type="error" variant="tonal" class="mt-4">{{ registerError }}</v-alert>
              <div class="d-flex ga-2 mt-4 flex-wrap">
                <v-btn color="primary" prepend-icon="mdi-book-plus" :disabled="!eligibility?.Eligible || registering" :loading="registering" @click="openRegister">
                  Đăng ký mượn sách
                </v-btn>
                <v-btn variant="outlined" to="/my-loans">Phiếu mượn của tôi</v-btn>
              </div>
              <div v-if="eligibility && !eligibility.Eligible" class="meta mt-2">
                Nút đăng ký bị khóa cho đến khi các mục chưa đạt ở trên được xử lý (trả sách quá hạn / đóng phạt tại quầy).
              </div>
            </template>
            <!-- P3: Đặt trước khi hết sách -->
            <template v-if="!auth.isStaff && book.AvailableCopies === 0">
              <v-alert v-if="resEligibility && !resEligibility.CanReserve && resEligibility.MyReservationStatus" type="info" variant="tonal" class="mt-4">
                <div class="font-weight-semibold">Bạn đã đặt trước đầu sách này</div>
                <div>Trạng thái: <strong>{{ reservationStatusLabel[resEligibility.MyReservationStatus] || resEligibility.MyReservationStatus }}</strong><span v-if="resEligibility.MyQueuePosition"> — Vị trí hàng chờ: {{ resEligibility.MyQueuePosition }} / {{ resEligibility.QueueLength }}</span></div>
                <v-btn variant="text" size="small" to="/my-reservations" class="mt-1">Xem đặt trước của tôi</v-btn>
              </v-alert>
              <v-alert v-else-if="resEligibility" :type="resEligibility.CanReserve ? 'success' : 'warning'" variant="tonal" class="mt-4">
                <div class="font-weight-semibold mb-1">{{ resEligibility.CanReserve ? 'Bạn đủ điều kiện đặt trước đầu sách này.' : 'Chưa đặt trước được:' }}</div>
                <div class="meta mb-1">Hàng chờ hiện tại: {{ resEligibility.QueueLength }} lượt ({{ resEligibility.WaitingCount }} đang chờ, {{ resEligibility.ReadyCount }} đã có sách chờ lấy).</div>
                <ul class="ml-4" style="line-height:1.6">
                  <li v-for="c in resEligibility.Checks" :key="c.Code"><v-icon size="16" :color="c.Passed ? 'success' : 'error'">{{ c.Passed ? 'mdi-check-circle' : 'mdi-close-circle' }}</v-icon> {{ c.Label }}<span v-if="!c.Passed && c.Detail"> — {{ c.Detail }}</span></li>
                </ul>
              </v-alert>
              <v-alert v-if="resSuccess" type="success" variant="tonal" class="mt-3">{{ resSuccess }} <v-btn variant="text" size="small" to="/my-reservations" class="ml-2">Xem đặt trước của tôi</v-btn></v-alert>
              <v-alert v-if="resError" type="error" variant="tonal" class="mt-3">{{ resError }}</v-alert>
              <div class="d-flex ga-2 mt-3 flex-wrap">
                <v-btn color="primary" prepend-icon="mdi-bookmark-plus-outline" :disabled="!resEligibility?.CanReserve || reserving" :loading="reserving" @click="confirmReserve">Đặt trước sách này</v-btn>
                <v-btn variant="outlined" to="/my-reservations">Đặt trước của tôi</v-btn>
              </div>
              <div class="meta mt-2">Đặt trước chỉ dành cho đầu sách hết sách. Khi có bản sao trả về, thư viện sẽ giữ sách cho người đầu hàng và thông báo cho bạn.</div>
            </template>
            <template v-else-if="!auth.isStaff && book.ReservationCount > 0">
              <v-alert type="info" variant="tonal" class="mt-4">Đầu sách đang có {{ book.ReservationCount }} lượt đặt trước ({{ book.WaitingReservations }} đang chờ, {{ book.ReadyReservations }} đã có sách chờ lấy). Bản sao trống sẽ ưu tiên cho người đặt trước đầu tiên (FIFO).</v-alert>
            </template>
            <v-alert v-else-if="auth.isStaff" type="info" variant="tonal" class="mt-4">
              Tài khoản nhân viên không đăng ký mượn sách. Hãy đăng nhập bằng tài khoản sinh viên để mượn sách.
            </v-alert>
          </v-col>
        </v-row>
      </v-card>

      <v-card elevation="0" class="mt-4 pa-4">
        <div class="section-title mb-3">Bản sao vật lý ({{ book.Copies.length }})</div>
        <v-table density="compact">
          <thead>
            <tr><th>Mã bản sao</th><th>Vị trí kệ</th><th>Tình trạng vật lý</th><th>Trạng thái</th></tr>
          </thead>
          <tbody>
            <tr v-for="c in book.Copies" :key="c.Id">
              <td class="mono">{{ c.CopyCode }}</td>
              <td>{{ c.ShelfLocation || '—' }}</td>
              <td>{{ c.Condition }}</td>
              <td><StatusChip :status="c.Status" /></td>
            </tr>
          </tbody>
        </v-table>
      </v-card>

      <!-- Dialog đăng ký mượn -->
      <v-dialog v-model="registerDialog" max-width="520">
        <v-card>
          <v-card-title>Đăng ký mượn — {{ book.Title }}</v-card-title>
          <v-card-text>
            <v-alert type="info" variant="tonal" class="mb-4">
              Sau khi đăng ký, thủ thư sẽ duyệt và gán một bản sao cụ thể. Bạn có <strong>{{ ruleHours ?? '…' }} giờ</strong> để đến quầy lấy sách sau khi được duyệt.
            </v-alert>
            <v-textarea v-model="note" label="Ghi chú cho thủ thư (tùy chọn)" rows="3" placeholder="Ví dụ: cần sách cho môn học tuần này…" />
            <v-alert v-if="registerError" type="error" variant="tonal" class="mt-2">{{ registerError }}</v-alert>
          </v-card-text>
          <v-card-actions>
            <v-spacer />
            <v-btn variant="text" @click="registerDialog = false">Hủy</v-btn>
            <v-btn color="primary" :loading="registering" @click="confirmRegister">Gửi đăng ký</v-btn>
          </v-card-actions>
        </v-card>
      </v-dialog>
    </template>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { api, errMsg, reservationStatusLabel } from '../api/http'
import { useAuth } from '../stores/auth'
import BookCover from '../components/BookCover.vue'
import StatusChip from '../components/StatusChip.vue'

const props = defineProps({ id: [String, Number] })
const auth = useAuth()
const book = ref(null)
const eligibility = ref(null)
const loading = ref(true)
const error = ref('')
const success = ref('')
const registerError = ref('')
const registering = ref(false)
const registerDialog = ref(false)
const note = ref('')
const resEligibility = ref(null)
const resSuccess = ref('')
const resError = ref('')
const reserving = ref(false)
const ruleHours = ref(null)

const fields = computed(() => (book.value ? [
  { k: 'ISBN', v: book.value.Isbn },
  { k: 'Danh mục', v: book.value.CategoryName },
  { k: 'Nhà xuất bản', v: book.value.Publisher || '—' },
  { k: 'Năm xuất bản', v: book.value.PublicationYear || '—' },
  { k: 'Ngôn ngữ', v: book.value.Language },
  { k: 'Số trang', v: book.value.PageCount || '—' },
  { k: 'Vị trí kệ', v: book.value.ShelfLocation || '—' },
  { k: 'Tổng bản sao', v: book.value.TotalCopies },
] : []))

async function loadReservationEligibility() {
  if (auth.isStaff) return
  try { resEligibility.value = (await api.get('/reservations/eligibility', { params: { bookId: props.id } })).data } catch { resEligibility.value = null }
  try { const r = (await api.get('/dashboard/loan-rule')).data; ruleHours.value = r.PickupWindowHours } catch { /* LoanRule doc tu API khi co the */ }
}
async function confirmReserve() {
  reserving.value = true; resError.value = ''; resSuccess.value = ''
  try {
    const { data } = await api.post('/reservations', { BookId: Number(props.id) })
    resSuccess.value = `Đã đặt trước thành công — vị trí hàng chờ ${data.QueuePosition} / ${data.QueueLength}. Thư viện sẽ thông báo khi có sách.`
    await loadReservationEligibility()
    book.value = (await api.get('/books/' + props.id)).data
  } catch (e) { resError.value = errMsg(e) } finally { reserving.value = false }
}
async function loadEligibility() {
  if (auth.isStaff) return
  try {
    eligibility.value = (await api.get('/loans/eligibility', { params: { bookId: props.id } })).data
  } catch { eligibility.value = null }
}

onMounted(async () => {
  try {
    book.value = (await api.get('/books/' + props.id)).data
    await loadEligibility()
    await loadReservationEligibility()
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    loading.value = false
  }
})

function openRegister() {
  registerError.value = ''
  note.value = ''
  registerDialog.value = true
}

async function confirmRegister() {
  registering.value = true
  registerError.value = ''
  success.value = ''
  try {
    const { data } = await api.post('/loans/register', { BookId: Number(props.id), Note: note.value || null })
    success.value = `Đăng ký thành công — mã phiếu ${data.LoanCode}. Thủ thư sẽ duyệt trong giờ làm việc.`
    registerDialog.value = false
    await loadEligibility()
    book.value = (await api.get('/books/' + props.id)).data
  } catch (e) {
    registerError.value = errMsg(e)
  } finally {
    registering.value = false
  }
}
</script>
<style scoped>
.elig-card { border-color: #d7e3dc; background: #fbfcfb; }
.elig-list { list-style: none; margin: 0; padding: 0; line-height: 1.7; font-size: 14px; }
.elig-list li { display: flex; gap: 6px; align-items: flex-start; }
.elig-fail { color: #b91c1c; }
</style>
