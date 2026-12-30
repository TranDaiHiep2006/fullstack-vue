<template>
  <div>
    <h1 class="page-title mb-4">Thẻ bạn đọc</h1>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-skeleton-loader v-if="loading" type="card" />
    <v-card v-else-if="u" elevation="0" class="pa-6">
      <v-row>
        <v-col cols="12" md="4">
          <v-avatar size="88" color="primary"><span class="text-h5 text-white">{{ initials }}</span></v-avatar>
          <div class="section-title mt-3">{{ u.FullName }}</div>
          <div class="meta mono">{{ u.Username }}</div>
          <v-chip :color="u.IsActive ? 'success' : 'error'" variant="tonal" class="mt-2">
            {{ u.IsActive ? 'Thẻ đang hoạt động' : 'Thẻ đã khóa' }}
          </v-chip>
          <div class="mt-4 d-flex ga-2 flex-wrap">
            <v-btn variant="outlined" to="/my-loans" prepend-icon="mdi-book-plus">Phiếu mượn</v-btn>
            <v-btn variant="outlined" to="/my-fines" prepend-icon="mdi-cash">Phạt của tôi</v-btn>
            <v-btn variant="outlined" to="/my-reservations" prepend-icon="mdi-bookmark-outline">Đặt trước của tôi</v-btn>
            <v-btn variant="outlined" prepend-icon="mdi-lock-reset" @click="pwDialog = true">Đổi mật khẩu</v-btn>
            <v-btn variant="outlined" to="/my-reservations" prepend-icon="mdi-bookmark-outline">Đặt trước của tôi</v-btn>
            <v-btn variant="outlined" prepend-icon="mdi-lock-reset" @click="pwDialog = true">Đổi mật khẩu</v-btn>
          </div>
        </v-col>
        <v-col md="8">
          <v-row dense>
            <v-col cols="6" md="4" v-for="f in fields" :key="f.k">
              <div class="meta">{{ f.k }}</div>
              <div class="font-weight-medium">{{ f.v }}</div>
            </v-col>
          </v-row>
          <v-divider class="my-5" />
          <div class="section-title mb-2">Tóm tắt mượn/trả (dữ liệu thật)</div>
          <v-row>
            <v-col cols="6" md="4">
              <v-card variant="outlined" class="pa-4 text-center">
                <div class="text-h5">{{ u.ActiveLoanCount }}</div>
                <div class="meta">Sách đang mượn / chờ lấy</div>
              </v-card>
            </v-col>
            <v-col cols="6" md="4">
              <v-card variant="outlined" class="pa-4 text-center">
                <div class="text-h5">{{ u.UnpaidFineCount }}</div>
                <div class="meta">Khoản phạt chưa đóng</div>
              </v-card>
            </v-col>
            <v-col cols="6" md="4">
              <v-card variant="outlined" class="pa-4 text-center">
                <div class="text-h5">{{ fmtMoney(u.UnpaidFineTotal) }}</div>
                <div class="meta">Tổng phạt chưa đóng</div>
              </v-card>
            </v-col>
          </v-row>
          <v-alert v-if="u.UnpaidFineTotal > 0" type="warning" variant="tonal" class="mt-4">
            Bạn có phạt chưa đóng — hệ thống đang chặn đăng ký mượn mới đến khi đóng phạt tại quầy. Xem chi tiết ở mục “Phạt của tôi”.
          </v-alert>
          <v-alert v-else type="success" variant="tonal" class="mt-4">
            Không có phạt chưa đóng. Bạn có thể đăng ký mượn sách mới (tối đa theo hạn mức hiển thị ở trang chi tiết sách).
          </v-alert>
          <div class="meta mt-3">
            Hạn thẻ: {{ fmtDate(u.CardExpiresAt) }}. Thẻ hết hạn sẽ bị chặn đăng ký mượn.
          </div>
        </v-col>
      </v-row>
    </v-card>
  </div>
<v-dialog v-model="pwDialog" max-width="460">
      <v-card>
        <v-card-title>Đổi mật khẩu</v-card-title>
        <v-card-text>
          <v-alert v-if="pwError" type="error" variant="tonal" class="mb-3">{{ pwError }}</v-alert>
          <v-alert v-if="pwMsg" type="success" variant="tonal" class="mb-3">{{ pwMsg }}</v-alert>
          <v-text-field v-model="pw.current" label="Mật khẩu hiện tại" type="password" class="mb-2" />
          <v-text-field v-model="pw.next" label="Mật khẩu mới (ít nhất 6 ký tự)" type="password" class="mb-2" />
          <v-text-field v-model="pw.confirm" label="Nhập lại mật khẩu mới" type="password" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="pwDialog=false">Đóng</v-btn><v-btn color="primary" :disabled="!pw.current || pw.next.length<6 || pw.next!==pw.confirm" :loading="pwBusy" @click="submitPw">Đổi mật khẩu</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  <v-dialog v-model="pwDialog" max-width="460">
      <v-card>
        <v-card-title>Đổi mật khẩu</v-card-title>
        <v-card-text>
          <v-alert v-if="pwError" type="error" variant="tonal" class="mb-3">{{ pwError }}</v-alert>
          <v-alert v-if="pwMsg" type="success" variant="tonal" class="mb-3">{{ pwMsg }}</v-alert>
          <v-text-field v-model="pw.current" label="Mật khẩu hiện tại" type="password" class="mb-2" />
          <v-text-field v-model="pw.next" label="Mật khẩu mới (ít nhất 6 ký tự)" type="password" class="mb-2" />
          <v-text-field v-model="pw.confirm" label="Nhập lại mật khẩu mới" type="password" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="pwDialog=false">Đóng</v-btn><v-btn color="primary" :disabled="!pw.current || pw.next.length<6 || pw.next!==pw.confirm" :loading="pwBusy" @click="submitPw">Đổi mật khẩu</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { useAuth } from '../stores/auth'
import { errMsg, fmtDate, fmtMoney, roleLabel } from '../api/http'

const auth = useAuth()
const u = ref(null)
const loading = ref(true)
const error = ref('')
const pwDialog = ref(false); const pwBusy = ref(false); const pwError = ref(''); const pwMsg = ref(''); const pw = ref({ current:'', next:'', confirm:'' })
async function submitPw(){ pwBusy.value=true; pwError.value=''; pwMsg.value=''; try { const { api } = await import('../api/http'); await api.post('/auth/change-password', { CurrentPassword: pw.value.current, NewPassword: pw.value.next }); pwMsg.value='Đổi mật khẩu thành công.'; pw.value={current:'',next:'',confirm:''} } catch(e){ pwError.value = errMsg(e) } finally { pwBusy.value=false } }
const initials = computed(() => (u.value ? u.value.FullName.trim().split(/\s+/).slice(-2).map((x) => x[0]).join('').toUpperCase() : ''))
const fields = computed(() => (u.value ? [
  { k: 'Mã sinh viên', v: u.value.Username },
  { k: 'Lớp', v: u.value.ClassCode || '—' },
  { k: 'Khoa', v: u.value.Faculty || '—' },
  { k: 'Email', v: u.value.Email },
  { k: 'Điện thoại', v: u.value.Phone || '—' },
  { k: 'Vai trò', v: roleLabel(u.value.Role) },
  { k: 'Ngày cấp thẻ', v: fmtDate(u.value.CardIssuedAt) },
  { k: 'Ngày hết hạn thẻ', v: fmtDate(u.value.CardExpiresAt) },
] : []))

onMounted(async () => {
  try { u.value = await auth.refresh() } catch (e) { error.value = errMsg(e) } finally { loading.value = false }
})
</script>
