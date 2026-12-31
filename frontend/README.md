# Frontend — Thư viện Đại học Đại Nam

Vue 3 + Vite + Vue Router + Pinia + Axios + Vuetify 4. Gọi ASP.NET Core API tại `http://localhost:5080/api` (đổi bằng `VITE_API_BASE` trong `frontend/.env`).

```powershell
npm install
npm run dev      # http://localhost:5173 (strictPort — báo lỗi nếu cổng bận)
npm run build    # production build vào dist/
npm run preview
```

Cổng 5173 bị chiếm bởi tiến trình Vite cũ sẽ khiến `npm run dev` báo lỗi rõ ràng (strictPort) thay vì tự chuyển sang 5174 — hãy đóng tiến trình cũ rồi chạy lại. Hướng dẫn chạy đầy đủ từ bản sao sạch xem `../README.md`.
