<template>
  <div class="cover" :style="{ background: book.CoverColor || '#14532d', width: size + 'px', height: size * 1.42 + 'px' }">
    <div class="cover-inner">
      <div class="cover-cat">{{ book.CategoryName || 'Thư viện Đại Nam' }}</div>
      <div class="cover-title" :style="{ fontSize: Math.max(11, size * 0.11) + 'px' }">{{ book.Title }}</div>
      <div class="cover-author">{{ book.Author }}</div>
      <div class="cover-isbn">{{ book.Isbn }}</div>
    </div>
  </div>
</template>

<script setup>
defineProps({
  book: { type: Object, required: true },
  size: { type: Number, default: 64 },
})
</script>

<style scoped>
.cover { border-radius: 6px; color: #fff; overflow: hidden; flex-shrink: 0; border: 1px solid #00000022; }
.cover-inner { height: 100%; padding: 10px 8px; display: flex; flex-direction: column; border-left: 4px solid #ffffff55; }
.cover-cat { font-size: 9px; text-transform: uppercase; letter-spacing: .06em; opacity: .85; }
.cover-title { font-weight: 700; line-height: 1.25; margin-top: auto; word-break: break-word; }
.cover-author { font-size: 11px; opacity: .9; margin-top: 6px; }
.cover-isbn { font-family: monospace; font-size: 9px; opacity: .7; margin-top: auto; }
</style>
