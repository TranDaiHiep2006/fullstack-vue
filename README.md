# Thư viện Đại học Đại Nam — Full-stack Library Management System

Hệ thống quản lý thư viện trường đại học (topic 20 — đồ án cá nhân full-stack).

## Chức năng bắt buộc (toàn bộ đồ án)
1. Tìm kiếm và duyệt sách
2. Đăng ký mượn sách
3. Xử lý mượn/trả
4. Tính phí phạt quá hạn

**Phase P3 (hiện tại):** đặt trước FIFO cho sách hết + quản lý bạn đọc + kiểm thử tự động xUnit (8 tests). P2 giữ nguyên: luồng mượn/trả/phạt hoàn chỉnh chạy thật — sinh viên đăng ký mượn (kiểm tra điều kiện bằng `LoanRule`: tối đa 5 cuốn, chặn khi quá hạn/phạt chưa đóng/trùng đầu sách/thẻ hết hạn), thủ thư duyệt (gán bản sao cụ thể → Reserved) hoặc từ chối kèm lý do, xác nhận lấy sách (hạn trả +14 ngày), sinh viên hủy đăng ký chờ duyệt và gia hạn 1 lần (+7 ngày), thủ thư xử lý trả theo mã phiếu/mã bản sao kèm tính phạt quá hạn theo ngày lịch Việt Nam, ghi nhận đóng phạt tại quầy và miễn phạt bởi Admin, thông báo + nhật ký kiểm toán cho mọi sự kiện quan trọng, hết hạn lấy sách tự động sau 48 giờ. Phase P1 (nền tảng, JWT 3 vai trò, catalog, quản lý sách/bản sao) được giữ nguyên và đã sửa các vấn đề tồn đọng (xem `REPORT.md`).

## Công nghệ
- Front-end: Vue 3 (Composition API, `<script setup>`), Vite 8, Vue Router, Pinia, Axios, **Vuetify 4.4.2**, Material Design Icons, font Be Vietnam Pro.
- Back-end: ASP.NET Core Web API (.NET 8 LTS — SDK 10.0.400 trên máy dev, target `net8.0`), Entity Framework Core 8.0.11 + SQL Server, JWT Bearer, `PasswordHasher<User>` (không lưu mật khẩu thô), Swagger/OpenAPI (chỉ bật ở Development).
- Database: SQL Server instance `.\TRANHIEP`, database `LibraryDb`.

## Cấu trúc repo
```
frontend/          Vue app (views theo feature: Catalog, BookDetail, MyLoans, MyFines, Notifications, Dashboard, Manage, Staff*)
backend/LibrarySystem.Api/   API (Controllers theo resource, Services/LoanService+ReservationService, DTOs, Data, Migrations)
backend/LibrarySystem.Api.Tests/  xUnit tests: dotnet test
docs/              architecture.md, database.md, api.md, screenshots/p3/ (và p2/)
AGENTS.md / CONTEXT.md / prompt.md / REPORT.md   file quy trình AI tạm thời (xóa ở cleanup cuối)
```

## Yêu cầu & cấu hình
- .NET SDK 8+, Node 20+ (kiểm chứng: SDK 10.0.400 build net8.0; Node v24.18.0 / npm 11.16.0), SQL Server local đã kiểm chứng.
- Không commit secret: tạo `backend/LibrarySystem.Api/appsettings.Development.json` (đã gitignore) từ `appsettings.example.json` với connection string + JWT key, hoặc dùng biến môi trường `ConnectionStrings__DefaultConnection`, `Jwt__Key`.

## Chạy back-end
```powershell
dotnet ef database update --project backend/LibrarySystem.Api --startup-project backend/LibrarySystem.Api
$env:ASPNETCORE_ENVIRONMENT="Development"; $env:ASPNETCORE_URLS="http://localhost:5080"
dotnet run --project backend/LibrarySystem.Api
```
API: http://localhost:5080/api/health · Swagger (Development): http://localhost:5080/swagger · App tự migrate + seed idempotent khi khởi động.

## Chạy front-end
```powershell
cd frontend
npm install
npm run dev        # http://localhost:5173 (strictPort: báo lỗi rõ nếu cổng bận — hãy đóng tiến trình Vite cũ)
npm run build
```
Front-end gọi API tại `VITE_API_BASE` (mặc định `http://localhost:5080/api`).

## Tài khoản demo (chỉ dùng học tập)
| Vai trò | Username | Mật khẩu | Tên |
|---|---|---|---|
| Sinh viên | `1871020223` | `123456` | Trần Đại Hiệp (CNTT18-10) — seed bị chặn mượn do quá hạn + phạt 10.000đ chưa đóng |
| Thủ thư | `thuthu` | `123456` | Phạm Thu Hằng |
| Quản trị | `admin` | `123456` | Quản trị thư viện |

## Quy tắc mượn hiện hành (LoanRule trong DB)
Tối đa 5 cuốn · hạn mượn 14 ngày · gia hạn 1 lần +7 ngày · lấy sách trong 48 giờ sau duyệt · phạt 5.000đ/ngày/cuốn quá hạn (theo ngày lịch VN) · chặn đăng ký mới khi có sách quá hạn hoặc phạt chưa đóng. Miễn phạt chỉ Admin kèm lý do.

## Trạng thái & giới hạn hiện tại
Chưa làm (phase sau): import Excel, báo cáo nâng cao/export, thanh toán phạt trực tuyến (ghi nhận đóng tại quầy), xử lý mất sách đầy đủ. P3 đã gồm: reservation queue end-to-end, quản lý bạn đọc (tạo/sửa/khóa thẻ/đặt lại mật khẩu), sửa lỗi hiển thị P2 (NaNđ, đơn giá phạt hard-code, ngày mm/dd/yyyy, role tiếng Anh, bảng ép/xem trên mobile). Xem `REPORT.md` và `CONTEXT.md`.
