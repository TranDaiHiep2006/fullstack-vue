# Thư viện Đại học Đại Nam — Full-stack Library Management System

Hệ thống quản lý thư viện trường đại học (topic 20 — đồ án cá nhân full-stack).

## Chức năng bắt buộc (toàn bộ đồ án)
1. Tìm kiếm và duyệt sách
2. Đăng ký mượn sách
3. Xử lý mượn/trả
4. Tính phí phạt quá hạn

**Phase P1 (hiện tại):** nền tảng full-stack chạy thật — database SQL Server, đăng nhập JWT theo vai trò (Student/Librarian/Admin), dữ liệu seed, tìm/lọc/sắp xếp/phân trang sách, chi tiết sách + bản sao, quản lý sách/bản sao cho Thủ thư & Quản trị, thẻ bạn đọc từ dữ liệu thật. Đăng ký mượn, duyệt/trả và đóng phạt là **P2** (schema đã chuẩn bị sẵn, chưa có màn hình giả).

## Công nghệ
- Front-end: Vue 3 (Composition API, `<script setup>`), Vite 8, Vue Router, Pinia, Axios, **Vuetify 4.4.2** (bản stable mới nhất tại thời điểm làm — npm dist-tag `latest`), Material Design Icons, font Be Vietnam Pro.
- Back-end: ASP.NET Core Web API (.NET 8 LTS — SDK 10.0.400 trên máy dev, target `net8.0`), Entity Framework Core 8.0.11 + SQL Server, JWT Bearer, `PasswordHasher<User>` của ASP.NET Core Identity (không lưu mật khẩu thô), Swagger/OpenAPI.
- Database: SQL Server instance local `.\TRANHIEP` mặc định, database `LibraryDb`.

## Cấu trúc repo
```
frontend/          Vue app
backend/LibrarySystem.Api/   ASP.NET Core API (Controllers, Data, DTOs, Models, Migrations)
docs/              architecture.md, database.md, screenshots/
prompt.md          prompt phase hiện tại
REPORT.md          báo cáo phase
```

## Yêu cầu
- .NET SDK 8+ (đã kiểm chứng 10.0.400 build net8.0), Node 20+ (đã kiểm chứng v24.18.0 / npm 11.16.0), SQL Server chạy local (đã kiểm chứng instance `TRANHIEP`).

## Cấu hình database & bí mật (quan trọng)
Không commit mật khẩu/JWT key thật. Tạo `backend/LibrarySystem.Api/appsettings.Development.json` (file này đã bị `.gitignore`) dựa trên `appsettings.example.json`:

```json
{
  "ConnectionStrings": { "DefaultConnection": "Server=.\\TRANHIEP;Database=LibraryDb;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False" },
  "Jwt": { "Key": "<đổi thành chuỗi ngẫu nhiên dài >= 32 ký tự>", "Issuer": "LibrarySystem", "Audience": "LibrarySystemClient", "ExpiryHours": 8 },
  "Cors": { "AllowedOrigins": ["http://localhost:5173"] }
}
```
Hoặc dùng biến môi trường: `ConnectionStrings__DefaultConnection`, `Jwt__Key`.

## Chạy back-end
```powershell
dotnet ef database update --project backend/LibrarySystem.Api --startup-project backend/LibrarySystem.Api
$env:ASPNETCORE_ENVIRONMENT="Development"; $env:ASPNETCORE_URLS="http://localhost:5080"
dotnet run --project backend/LibrarySystem.Api
```
- API: http://localhost:5080/api/health · Swagger: http://localhost:5080/swagger
- Khi khởi động app tự `MigrateAsync()` + seed idempotent (chạy lại không nhân đôi dữ liệu).

## Chạy front-end
```powershell
cd frontend
npm install
npm run dev        # http://localhost:5173
npm run build      # production build
```
Front-end gọi API tại `VITE_API_BASE` (mặc định `http://localhost:5080/api`, có thể tạo `frontend/.env`).

## Tài khoản demo (chỉ dùng học tập)
| Vai trò | Username | Mật khẩu | Tên |
|---|---|---|---|
| Sinh viên | `1871020223` | `123456` | Trần Đại Hiệp (CNTT18-10) |
| Thủ thư | `thuthu` | `123456` | Phạm Thu Hằng |
| Quản trị | `admin` | `123456` | Quản trị thư viện |

Seed: 8 danh mục, 60+ đầu sách tiếng Việt đại học, ~180 bản sao (phân bố không đều, đa số Available, có Borrowed/Repair/Withdrawn), 30+ sinh viên, phiếu mượn/phạt mẫu ở nhiều trạng thái, 1 `LoanRule` mặc định (tối đa mượn 5 cuốn, 14 ngày, gia hạn 1 lần +7 ngày, lấy sách 48h, phạt 5.000đ/ngày/cuốn, chặn mượn khi quá hạn/phạt chưa đóng).

## Seed lại / reset
Xoá database `LibraryDb` rồi khởi động lại API (migration + seed chạy lại). Không có lệnh reset riêng trong P1.

## Trạng thái phase
P1 hoàn thành phần foundation + catalog. Chưa làm (P2+): đăng ký/duyệt mượn, trả sách, tính & đóng phạt, đặt trước, thông báo, import Excel, báo cáo. Xem `REPORT.md`.
