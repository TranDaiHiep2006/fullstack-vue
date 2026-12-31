<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div>
        <h1 class="page-title">Nhập sách từ Excel</h1>
        <div class="meta">Tải mẫu → chọn file → xem trước lỗi → xác nhận nhập. Dòng hợp lệ được nhập, dòng lỗi bị bỏ qua và báo cáo ở kết quả.</div>
      </div>
      <v-btn variant="outlined" prepend-icon="mdi-download" :loading="downloadingTemplate" @click="downloadTemplate">Tải file mẫu .xlsx</v-btn>
    </div>

    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-alert v-if="msg" type="success" variant="tonal" class="mb-4">{{ msg }}</v-alert>

    <v-card elevation="0" class="pa-5 mb-4">
      <v-row dense>
        <v-col cols="12" md="4">
          <v-select v-model="mode" :items="modes" label="Chế độ nhập" />
          <div class="meta">{{ modeHint }}</div>
        </v-col>
        <v-col cols="12" md="5">
          <v-file-input v-model="file" label="Chọn file .xlsx hoặc .csv (tối đa 5MB)" accept=".xlsx,.csv" prepend-icon="mdi-file-excel-outline" show-size clearable />
        </v-col>
        <v-col cols="12" md="3">
          <v-checkbox v-model="createCategory" label="Tạo danh mục mới nếu chưa có" density="compact" />
        </v-col>
      </v-row>
      <div class="d-flex ga-2 flex-wrap mt-2">
        <v-btn color="primary" prepend-icon="mdi-eye-outline" :loading="busyPreview" :disabled="!file" @click="doPreview">Xem trước</v-btn>
        <v-btn color="success" prepend-icon="mdi-import" :loading="busyCommit" :disabled="!preview || preview.ValidRows === 0" @click="doCommit">Xác nhận nhập {{ preview ? `(${preview.ValidRows} dòng hợp lệ)` : '' }}</v-btn>
        <v-btn variant="text" @click="resetAll">Xóa</v-btn>
      </div>
      <div class="meta mt-2">An toàn: chế độ mặc định “Chỉ tạo mới” không ghi đè đầu sách đã có. File tải lên không được lưu trên máy chủ.</div>
    </v-card>

    <template v-if="preview">
      <v-row class="mb-4">
        <v-col cols="6" md="3"><v-card elevation="0" class="pa-4"><div class="meta">Tổng dòng</div><div class="text-h5 font-weight-bold">{{ preview.TotalRows }}</div></v-card></v-col>
        <v-col cols="6" md="3"><v-card elevation="0" class="pa-4"><div class="meta">Hợp lệ</div><div class="text-h5 font-weight-bold text-success">{{ preview.ValidRows }}</div></v-card></v-col>
        <v-col cols="6" md="3"><v-card elevation="0" class="pa-4"><div class="meta">Có lỗi</div><div class="text-h5 font-weight-bold" :class="preview.InvalidRows ? 'text-error' : ''">{{ preview.InvalidRows }}</div></v-card></v-col>
        <v-col cols="6" md="3"><v-card elevation="0" class="pa-4"><div class="meta">Sẽ tạo / cập nhật / thêm bản sao</div><div class="font-weight-bold mt-1">{{ preview.CreateTitles }} tạo mới • {{ preview.UpdateTitles }} cập nhật • {{ preview.AddCopiesTitles }} thêm bản sao</div><div v-if="preview.CreateCategories" class="meta">Tạo {{ preview.CreateCategories }} danh mục mới</div></v-card></v-col>
      </v-row>
      <v-card elevation="0">
        <div class="pa-4 pb-0 section-title">Xem trước từng dòng</div>
        <div class="overflow-x-auto"><v-table density="compact">
          <thead><tr><th>Dòng</th><th>Đầu sách</th><th>ISBN</th><th>Danh mục</th><th>Năm</th><th>Bản sao</th><th>Hành động</th><th>Kết quả</th></tr></thead>
          <tbody>
            <tr v-for="r in preview.Rows" :key="r.RowNumber">
              <td>{{ r.RowNumber }}</td>
              <td><div class="font-weight-medium">{{ r.Title || '—' }}</div><div class="meta">{{ r.Author || '—' }}</div></td>
              <td class="mono">{{ r.Isbn || '—' }}</td>
              <td>{{ r.Category || '—' }}</td>
              <td>{{ r.PublicationYear || '—' }}</td>
              <td><span class="mono">{{ r.CopyCodes || (r.CopyQuantity ? r.CopyQuantity + ' bản (tự sinh mã)' : '—') }}</span></td>
              <td>{{ actionLabel(r.Action) }}</td>
              <td style="min-width:240px">
                <v-chip :color="r.Status === 'Valid' ? 'success' : 'error'" variant="tonal" size="small">{{ r.Status === 'Valid' ? 'Hợp lệ' : 'Lỗi' }}</v-chip>
                <div v-for="(e, i) in r.Errors" :key="i" class="meta" style="color:#b91c1c">{{ e.Field }}: {{ e.Message }}</div>
                <div v-for="(w, i) in r.Warnings" :key="'w'+i" class="meta" style="color:#92400e">{{ w }}</div>
              </td>
            </tr>
            <tr v-if="!preview.Rows.length"><td colspan="8" class="text-center py-8 meta">File không có dòng dữ liệu nào.</td></tr>
          </tbody>
        </v-table></div>
      </v-card>
    </template>

    <template v-if="result">
      <v-card elevation="0" class="pa-5 mt-4">
        <div class="section-title mb-3">Kết quả nhập — {{ result.FileName }}</div>
        <v-row dense>
          <v-col cols="6" md="3"><div class="meta">Đầu sách mới</div><div class="text-h6 font-weight-bold">{{ result.CreatedTitles }}</div></v-col>
          <v-col cols="6" md="3"><div class="meta">Đầu sách cập nhật</div><div class="text-h6 font-weight-bold">{{ result.UpdatedTitles }}</div></v-col>
          <v-col cols="6" md="3"><div class="meta">Bản sao đã tạo</div><div class="text-h6 font-weight-bold">{{ result.CreatedCopies }}</div></v-col>
          <v-col cols="6" md="3"><div class="meta">Dòng bị bỏ qua</div><div class="text-h6 font-weight-bold">{{ result.SkippedRows }}</div></v-col>
        </v-row>
        <div class="meta mt-2">Danh mục mới: {{ result.CreatedCategories }} • Tổng dòng: {{ result.TotalRows }}</div>
        <div v-if="result.Errors?.length" class="mt-4">
          <div class="font-weight-semibold mb-2">Dòng lỗi đã bỏ qua</div>
          <v-btn size="small" variant="outlined" prepend-icon="mdi-download" @click="downloadErrors">Tải báo cáo lỗi (CSV)</v-btn>
          <div class="overflow-x-auto mt-2"><v-table density="compact">
            <thead><tr><th>Dòng</th><th>Lỗi</th></tr></thead>
            <tbody>
              <tr v-for="r in result.Errors" :key="r.RowNumber"><td>{{ r.RowNumber }}</td><td><div v-for="(e,i) in r.Errors" :key="i" style="color:#b91c1c">{{ e.Field }}: {{ e.Message }}</div></td></tr>
            </tbody>
          </v-table></div>
        </div>
        <v-btn class="mt-4" color="primary" to="/manage">Xem trong Quản lý sách</v-btn>
      </v-card>
    </template>
  </div>
</template>

<script setup>
import { ref, computed } from 'vue'
import { api, errMsg, downloadBlob } from '../api/http'

const modes = [
  { title: 'Chỉ tạo đầu sách mới (an toàn)', value: 'CreateOnly' },
  { title: 'Cập nhật đầu sách theo ISBN', value: 'UpdateByIsbn' },
  { title: 'Chỉ thêm bản sao cho ISBN đã có', value: 'AddCopies' },
]
const mode = ref('CreateOnly')
const modeHint = computed(() => ({
  CreateOnly: 'Không ghi đè dữ liệu cũ; ISBN đã tồn tại sẽ bị báo lỗi.',
  UpdateByIsbn: 'Cập nhật thông tin đầu sách đã có theo ISBN; ISBN mới sẽ được tạo.',
  AddCopies: 'Không sửa đầu sách; chỉ thêm bản sao vật lý mới.',
}[mode.value]))
const file = ref(null)
const createCategory = ref(false)
const preview = ref(null)
const result = ref(null)
const error = ref('')
const msg = ref('')
const busyPreview = ref(false)
const busyCommit = ref(false)
const downloadingTemplate = ref(false)

function actionLabel(a) {
  return { CreateTitle: 'Tạo đầu sách mới', UpdateTitle: 'Cập nhật đầu sách', AddCopies: 'Thêm bản sao', Error: 'Không nhập' }[a] || a
}
function pickFile() {
  const f = Array.isArray(file.value) ? file.value[0] : file.value
  return f || null
}
async function downloadTemplate() {
  downloadingTemplate.value = true; error.value = ''
  try {
    const r = await api.get('/import/template', { responseType: 'blob' })
    downloadBlob(r.data, 'mau-import-sach.xlsx')
  } catch (e) { error.value = errMsg(e) } finally { downloadingTemplate.value = false }
}
function formData() {
  const fd = new FormData()
  fd.append('file', pickFile())
  fd.append('mode', mode.value)
  fd.append('createCategory', String(createCategory.value))
  return fd
}
async function doPreview() {
  error.value = ''; msg.value = ''; result.value = null; preview.value = null
  const f = pickFile()
  if (!f) { error.value = 'Hãy chọn file .xlsx hoặc .csv.'; return }
  if (f.size > 5 * 1024 * 1024) { error.value = 'File vượt quá giới hạn 5MB.'; return }
  busyPreview.value = true
  try { preview.value = (await api.post('/import/preview', formData())).data }
  catch (e) { error.value = errMsg(e) } finally { busyPreview.value = false }
}
async function doCommit() {
  error.value = ''; busyCommit.value = true
  try {
    result.value = (await api.post('/import/commit', formData())).data
    msg.value = `Đã nhập xong: tạo ${result.value.CreatedTitles} đầu sách, cập nhật ${result.value.UpdatedTitles}, thêm ${result.value.CreatedCopies} bản sao, bỏ qua ${result.value.SkippedRows} dòng lỗi.`
    preview.value = null
  } catch (e) { error.value = errMsg(e) } finally { busyCommit.value = false }
}
function errorsToCsv() {
  let s = '﻿Dòng;Trường;Lỗi\r\n'
  for (const r of result.value.Errors) for (const e of r.Errors) s += `${r.RowNumber};"${e.Field}";"${e.Message.replaceAll('"', '""')}"\r\n`
  return new Blob([s], { type: 'text/csv;charset=utf-8' })
}
function downloadErrors() { downloadBlob(errorsToCsv(), 'bao-cao-loi-import.csv') }
function resetAll() { file.value = null; preview.value = null; result.value = null; error.value = ''; msg.value = '' }
</script>
