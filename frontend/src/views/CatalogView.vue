<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div>
        <h1 class="page-title">Danh mục sách</h1>
        <div class="meta">{{ total }} đầu sách — dữ liệu thật từ API</div>
      </div>
    </div>
    <v-card elevation="0" class="pa-4 mb-4">
      <v-row dense>
        <v-col cols="12" md="4">
          <v-text-field v-model="q.keyword" label="Tìm theo tên sách, tác giả, ISBN" prepend-inner-icon="mdi-magnify" clearable @update:model-value="debounced" />
        </v-col>
        <v-col cols="6" md="2">
          <v-select v-model="q.categoryId" :items="categories" item-title="Name" item-value="Id" label="Danh mục" clearable @update:model-value="load" />
        </v-col>
        <v-col cols="6" md="2">
          <v-select v-model="q.language" :items="languages" label="Ngôn ngữ" clearable @update:model-value="load" />
        </v-col>
        <v-col cols="6" md="2">
          <v-select v-model="q.availability" :items="avails" label="Tình trạng" clearable @update:model-value="load" />
        </v-col>
        <v-col cols="6" md="2">
          <v-select v-model="q.sort" :items="sorts" label="Sắp xếp" @update:model-value="load" />
        </v-col>
      </v-row>
    </v-card>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-skeleton-loader v-if="loading" type="list-item-avatar-three-line@6" />
    <v-card v-else-if="items.length" elevation="0">
      <v-list lines="two">
        <template v-for="(b, i) in items" :key="b.Id">
          <v-list-item @click="$router.push('/books/' + b.Id)" class="py-3">
            <template #prepend><BookCover :book="b" :size="56" /></template>
            <v-list-item-title class="font-weight-semibold">{{ b.Title }}</v-list-item-title>
            <v-list-item-subtitle>{{ b.Author }} • {{ b.Publisher || '—' }} ({{ b.PublicationYear || '—' }}) • <span class="mono">ISBN {{ b.Isbn }}</span></v-list-item-subtitle>
            <div class="meta mt-1">{{ b.CategoryName }} • Kệ {{ b.ShelfLocation || '—' }} • {{ b.TotalCopies }} bản, còn {{ b.AvailableCopies }} bản<span v-if="b.ReservationCount"> • {{ b.ReservationCount }} lượt đặt trước</span></div>
            <template #append>
              <v-chip :color="b.IsAvailable ? 'success' : 'error'" variant="tonal" size="small">{{ b.IsAvailable ? 'Còn sách' : 'Hết sách' }}</v-chip>
            </template>
          </v-list-item>
          <v-divider v-if="i < items.length - 1" />
        </template>
      </v-list>
    </v-card>
    <v-card v-else elevation="0" class="pa-10 text-center">
      <v-icon size="48" color="grey">mdi-book-search-outline</v-icon>
      <div class="section-title mt-3">Không tìm thấy sách</div>
      <div class="meta">Thử đổi từ khóa hoặc bỏ bớt bộ lọc.</div>
    </v-card>
    <v-pagination v-if="pages > 1" v-model="q.page" :length="pages" class="mt-4" @update:model-value="load" color="primary" />
  </div>
</template>

<script setup>
import { ref, reactive, onMounted } from 'vue'
import { api, errMsg } from '../api/http'
import BookCover from '../components/BookCover.vue'

const items = ref([])
const categories = ref([])
const total = ref(0)
const pages = ref(1)
const loading = ref(false)
const error = ref('')
const q = reactive({ keyword: '', categoryId: null, language: null, availability: null, sort: 'title', page: 1, pageSize: 12 })
const languages = ['Tiếng Việt', 'Tiếng Anh', 'Tiếng Nhật', 'Tiếng Hàn', 'Tiếng Trung']
const avails = [
  { title: 'Còn sách', value: 'available' },
  { title: 'Hết sách', value: 'unavailable' },
]
const sorts = [
  { title: 'Tên A–Z', value: 'title' },
  { title: 'Tên Z–A', value: 'title_desc' },
  { title: 'Năm mới nhất', value: 'year_desc' },
  { title: 'Năm cũ nhất', value: 'year_asc' },
  { title: 'Tác giả', value: 'author' },
]

let timer
function debounced() {
  clearTimeout(timer)
  q.page = 1
  timer = setTimeout(load, 400)
}

async function load() {
  loading.value = true
  error.value = ''
  try {
    const { data } = await api.get('/books', { params: q })
    items.value = data.Items
    total.value = data.TotalCount
    pages.value = data.TotalPages
  } catch (e) {
    error.value = errMsg(e)
  } finally {
    loading.value = false
  }
}

onMounted(async () => {
  try { categories.value = (await api.get('/categories')).data } catch { /* bỏ qua */ }
  load()
})
</script>
