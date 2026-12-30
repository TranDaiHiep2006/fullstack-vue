<template>
  <v-container fluid class="fill-height" style="background:#f5f6f7">
    <v-row justify="center">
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
          <v-expansion-panels class="mt-4">
            <v-expansion-panel title="Tài khoản demo (chỉ dùng học tập)">
              <v-card-text class="meta mono" style="font-size:13px;line-height:1.9">
                Sinh viên: 1871020223 / 123456<br>
                Thủ thư: thuthu / 123456<br>
                Quản trị: admin / 123456
              </v-card-text>
            </v-expansion-panel>
          </v-expansion-panels>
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
