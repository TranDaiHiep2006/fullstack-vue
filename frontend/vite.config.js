import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vite'

// strictPort: true — báo lỗi rõ ràng nếu cổng 5173 bận thay vì âm thầm chuyển sang 5174
// (đây là cách chẩn đoán lỗi "npm run dev OOM" ở P1: thực tế là tiến trình cũ chiếm cổng).
export default defineConfig({
  plugins: [vue()],
  server: {
    port: 5173,
    strictPort: true,
    host: 'localhost',
  },
})
