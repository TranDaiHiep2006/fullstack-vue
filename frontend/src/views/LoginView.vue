<template>
  <v-container fluid class="fill-height" style="background:#f5f6f7">
    <v-row justify="center" align="center">
      <v-col cols="12" sm="8" md="5" lg="4">
        <v-card elevation="0" class="pa-8">
          <div class="d-flex align-center ga-3 mb-2">
            <v-avatar color="primary" rounded="lg"><v-icon color="white">mdi-book-open-variant</v-icon></v-avatar>
            <div>
              <div class="text-h6 font-weight-bold">Thư viện Đại học Đại Nam</div>
              <div class="meta">Hệ thống quản lý thư viện — Đăng nhập</div>
            </div>
          </div>
          <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
          <v-form @submit.prevent="submit">
            <v-text-field v-model="form.username" label="Mã sinh viên / Tên đăng nhập" prepend-inner-icon="mdi-account" required class="mb-2" />
            <v-text-field v-model="form.password" label="Mật khẩu" type="password" prepend-inner-icon="mdi-lock" required class="mb-2" />
            <v-btn type="submit" color="primary" block size="large" :loading="loading">Đăng nhập</v-btn>
          </v-form>
<div class="meta mt-5 pa-3" style="background:#f8fafc;border:1px solid #e2e8f0;border-radius:8px">
            <div class="d-flex align-center ga-2 mb-1"><v-icon size="16" color="primary">mdi-clock-outline</v-icon><span><strong>Giờ mở cửa:</strong> Thứ Hai – Thứ Sáu 07:30–17:00 · Thứ Bảy 08:00–12:00</span></div>
            <div class="d-flex align-center ga-2"><v-icon size="16" color="primary">mdi-map-marker-outline</v-icon><span><strong>Địa điểm:</strong> Tầng 2, Khu giảng đường – Trường Đại học Đại Nam, 56 Vũ Trọng Phụng, Hà Nội</span></div>
          </div>
          <div class="meta mt-3 text-center">
            Cần hỗ trợ đăng nhập? Liên hệ quầy thư viện. <button type="button" class="text-primary font-weight-medium" style="background:none;border:none;cursor:pointer" @click="showDemo = !showDemo">Xem tài khoản demo học tập</button>
          </div>
          <v-expand-transition>
            <div v-if="showDemo" class="meta mono mt-2 pa-3" style="font-size:12.5px;line-height:1.8;background:#fffbeb;border:1px solid #fde68a;border-radius:8px">
              Sinh viên: 1871020223 / 123456<br>Thủ thư: thuthu / 123456<br>Quản trị: admin / 123456
            </div>
          </v-expand-transition>
        </v-card>
      </v-col>
    </v-row>
  </v-container>
</template>

<script setup>
import { ref, reactive } from 'vue'
import { useRouter } from 'vue-router'
import { useAuth } from '../stores/auth'
import { errMsg } from '../api/http'

const auth = useAuth()
const router = useRouter()
const form = reactive({ username: '', password: '' })
const loading = ref(false)
const error = ref('')
const showDemo = ref(false)

async function submit() {
  loading.value = true
  error.value = ''
  try {
    await auth.login(form.username.trim(), form.password)
    router.push('/catalog')
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    loading.value = false
  }
}
</script>
