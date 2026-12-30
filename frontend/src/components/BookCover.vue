<template>
  <div class="cover" :style="{ background: book.CoverColor || '#14532d', width: size + 'px', height: size * 1.42 + 'px' }">
    <div v-if="size >= 110" class="cover-inner">
      <div class="cover-cat">{{ book.CategoryName || 'Thư viện Đại Nam' }}</div>
      <div class="cover-title" :style="{ fontSize: Math.max(13, size * 0.11) + 'px' }">{{ book.Title }}</div>
      <div class="cover-author">{{ book.Author }}</div>
      <div class="cover-isbn">{{ book.Isbn }}</div>
    </div>
    <div v-else class="cover-thumb">
      <div class="cover-initials">{{ initials }}</div>
      <div class="cover-thumb-cat">{{ shortCat }}</div>
    </div>
  </div>
</template>

<script setup>
import { computed } from 'vue'
const props = defineProps({
  book: { type: Object, required: true },
  size: { type: Number, default: 64 },
})
const initials = computed(() => (props.book.Title || '?').trim().split(/\s+/).map((w) => w[0]).filter(Boolean).slice(0, 2).join('').toUpperCase())
const shortCat = computed(() => {
  const c = props.book.CategoryName || ''
  const map = { 'Công nghệ thông tin': 'CNTT', 'Kinh tế': 'KT', 'Ngoại ngữ': 'NN', 'Luật': 'L', 'Y học': 'YH', 'Toán – Cơ bản': 'TOÁN', 'Lý luận chính trị': 'LLCT', 'Văn học': 'VH' }
  return map[c] || c.slice(0, 6).toUpperCase() || 'ĐHĐN'
})
</script>

<style scoped>
.cover { border-radius: 6px; color: #fff; overflow: hidden; flex-shrink: 0; border: 1px solid #00000022; }
.cover-inner { height: 100%; padding: 12px 10px; display: flex; flex-direction: column; border-left: 4px solid #ffffff55; }
.cover-cat { font-size: 9px; text-transform: uppercase; letter-spacing: .06em; opacity: .85; }
.cover-title { font-weight: 700; line-height: 1.25; margin-top: auto; word-break: break-word; }
.cover-author { font-size: 12px; opacity: .9; margin-top: 6px; }
.cover-isbn { font-family: monospace; font-size: 10px; opacity: .7; margin-top: auto; }
.cover-thumb { height: 100%; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 4px; padding: 6px; border-left: 3px solid #ffffff55; text-align: center; }
.cover-initials { font-size: 20px; font-weight: 700; line-height: 1; }
.cover-thumb-cat { font-size: 8.5px; letter-spacing: .08em; opacity: .85; text-transform: uppercase; }
</style>
