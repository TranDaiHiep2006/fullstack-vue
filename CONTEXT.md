# CONTEXT.md — Trạng thái hiện tại sau P4

> Đọc sau `AGENTS.md`, trước `prompt.md`. File tạm thời — xóa ở cleanup cuối.

## Sản phẩm

Website quản lý thư viện trường đại học (topic 20) — Đại học Đại Nam. Vue 3 SPA ↔ ASP.NET Core 8 API ↔ EF Core 8 ↔ SQL Server (`.\TRANHIEP` / `LibraryDb`).

## Đã triển khai
- **P1**: nền tảng, JWT 3 vai trò, seed, catalog tìm/lọc/phân trang, quản lý sách/bản sao, dashboard đếm thật.
- **P2**: luồng mượn/trả/phạt đầy đủ — đăng ký → kiểm tra điều kiện → duyệt/từ chối → lấy sách → gia hạn/hủy → trả + tính phạt → đóng/miễn phạt → thông báo + nhật ký kiểm toán. Hết hạn lấy sách tự động (lazy expiration).
- **P3**: sửa lỗi hiển thị P2 + đặt trước FIFO end-to-end + quản lý bạn đọc + automated tests xUnit.
- **P4 (hiện tại)**: Excel import preview/commit, reports & export, lost/damaged handling, LoanRule settings (Admin), audit-log viewer, demo cleanup/reset guard, thống nhất counts, sửa triệt để lỗi screenshot/smoke-data/daily-fine của P3. Tests xUnit **15/15 PASS**. Chi tiết `REPORT.md`.

## Kiến trúc & thư mục
- `backend/LibrarySystem.Api/`: `Program.cs`, `Models/Entities.cs`, `Data/AppDbContext.cs` + `SeedData.cs`, `DTOs/Dtos.cs` + `DTOs/P4Dtos.cs`, `Services/LoanService.cs` + `ReservationService.cs` + `ImportService.cs` (ClosedXML 0.104.2 MIT) + `ReportService.cs` + `DemoService.cs`, `Controllers/`: Auth, Books, Loans, Fines, Notifications, Reservations, Users, **P4Controllers.cs** (Import/Reports/AuditLogs/Admin loan-rule+demo).
- `backend/LibrarySystem.Api.Tests/`: xUnit + EF InMemory — `dotnet test backend/LibrarySystem.Api.Tests/LibrarySystem.Api.Tests.csproj` → **15 passed, 0 failed**.
- `frontend/src/`: views gồm Login, Catalog, BookDetail, Profile, MyLoans, MyFines, Notifications, MyReservations, Dashboard, Manage, StaffLoans, StaffReturns (outcome Lost/Damaged + bồi thường), StaffFines, StaffReservations, Readers, **ImportBooks, Reports, AuditLogs, Settings**. Router lazy-load; drawer responsive (<960px temporary + menu button).
- JSON PascalCase thống nhất. Lỗi: `{code, message, details}`.

## Thực thể DB & quan hệ
User 1–n Loan/Fine/Reservation/Notification · Category 1–n Book · Book 1–n BookCopy · BookCopy 1–n Loan/Reservation(khi Ready) · Loan 1–n Fine · Reservation → Loan khi Fulfilled. FK Restrict; unique: Username, ISBN, CopyCode, LoanCode, Category Slug.
P4 migration `20261230225912_P4ImportReportsLostBook`: Book thêm `ReplacementPrice` (nullable); Fine thêm `ChargeType` (Overdue/LostBook/DamagedBook); Loan status thêm `Lost`.

## LoanRule (singleton trong DB)
MaxBooks=5, LoanDays=14, RenewalDays=7, MaxRenewals=1, PickupWindowHours=48, DailyFine=5000đ, BlockOnOverdue=true, BlockOnUnpaidFine=true. Admin sửa tại `/staff/settings` (validate + audit cũ→mới); chỉ áp dụng tương lai.

## State machine
Loan: `PendingApproval → ApprovedWaitingPickup → Borrowed → Returned`; `Rejected`; `Cancelled`; **`Lost`** (báo mất). Overdue suy diễn từ Borrowed + DueDate quá khứ (ngày lịch VN). Bản sao: duyệt gán (→Reserved), lấy →Borrowed, trả thường →Available, hư →`Damaged`, mất →`Lost`, tìm thấy →Available (CopyFound, không xóa bồi thường). Reservation: `Waiting → ReadyForPickup → Fulfilled/Cancelled/Expired` (lazy); copy Lost/Damaged không bao giờ gán cho reservation.

## API (P4 chính)
- Import: `GET /import/template`, `POST /import/preview`, `POST /import/commit` (Librarian/Admin; modes CreateOnly/UpdateByIsbn/AddCopies; valid rows import, invalid rows skipped+reported; no uploaded file stored).
- Reports: `GET /reports/loans-by-month|overdue|fines|inventory|top-books|top-readers|reservations` + export csv/xlsx (Librarian/Admin).
- Lost/damaged: `POST /loans/return {Outcome, CompensationAmount?}`, `POST /book-copies/{id}/found`.
- Settings/demo: `GET|PUT /admin/loan-rule` (Admin ghi), `GET /admin/demo/snapshot`, `POST /admin/demo/cleanup-smoke {CLEAN_SMOKE_DATA}`, `POST /admin/demo/reset {RESET_DEMO_DATA}` (Admin + Development only).
- Audit: `GET /audit-logs` + `/export` (Librarian/Admin).
Chi tiết `docs/api.md`.

## Routes FE
`/login` · `/catalog` · `/books/:id` · `/profile` · `/my-loans` · `/my-fines` · `/my-reservations` · `/notifications` · `/dashboard` · `/manage` · `/staff/loans/pending` · `/staff/loans` · `/staff/returns` · `/staff/fines` · `/staff/reservations` · `/staff/readers` · `/staff/import` · `/staff/reports` · `/staff/audit-logs` · `/staff/settings`

## Tài khoản demo
Sinh viên `1871020223/123456` (bị chặn mượn: quá hạn + phạt 10.000đ) · Sinh viên sạch cho screenshot `1871020022/123456` · Thủ thư `thuthu/123456` · Admin `admin/123456` · Sinh viên khóa demo `1871020999` (đã khóa thẻ). Mật khẩu tạm tạo/đặt lại chỉ hiển thị 1 lần (course-demo flow).

## Counts thống nhất (final, DB dev)
TotalTitles=61, ActiveTitles=61, TotalTitlesAll=61, TotalCopies=212, AvailableCopies=148, TotalAccounts=34, ActiveReaders=31, LockedAccounts=1, TotalCategories=8, ActiveLoans=3 (PendingApprovals=2, Borrowed=1 hiển thị), OverdueLoans=1, UnpaidFines=1 khoản 10.000đ, WaitingReservations=0, ReadyReservations=0. Dashboard/Readers/Catalog dùng cùng định nghĩa này (`GET /admin/demo/snapshot`).

## Quyết định kỹ thuật
- ClosedXML 0.104.2 (MIT) cho import/export .xlsx; không chạy macro; file upload không lưu trên server.
- Bồi thường mất/hư: số staff nhập, fallback `Book.ReplacementPrice`; tách `ChargeType` khỏi phạt quá hạn (DailyRate=0 cho bồi thường).
- StaffReturns: `dailyFine` khởi tạo null; chỉ hiển thị preview khi API trả thật; lỗi tải rule → alert, không âm thầm dùng 5.000đ.
- Demo cleanup chỉ xóa bản ghi smoke theo pattern đã đánh dấu; reset toàn bộ chỉ Development + Admin + confirmation phrase.
- Route lazy loading; chunk Vuetify chính vẫn >500kB (ghi nhận, không chặn tính năng).

## Hạn chế đã biết
Chưa thanh toán phạt/bồi thường online (ghi nhận tại quầy), chưa xử lý thiếu sách kiểu thư viện lớn, chưa background job (lazy expiration như cũ). Screenshot P4 được capture bằng CDP `Page.captureScreenshot` ở đúng viewport và kiểm chứng lại kích thước thật từ file PNG (xem REPORT §14).

## Chạy
```powershell
dotnet ef database update --project backend/LibrarySystem.Api --startup-project backend/LibrarySystem.Api
$env:ASPNETCORE_ENVIRONMENT="Development"; $env:ASPNETCORE_URLS="http://localhost:5080"
dotnet run --project backend/LibrarySystem.Api   # 5080, Swagger /swagger (Development)
dotnet test backend/LibrarySystem.Api.Tests/LibrarySystem.Api.Tests.csproj
cd frontend; npm install; npm run dev            # 5173 (strictPort)
npm run build
```

## Phase tiếp theo khuyến nghị
Cleanup cuối nộp bài: xóa `AGENTS.md`, `CONTEXT.md`, `prompt.md`, `REPORT.md` khỏi repo sau khi chốt bản cuối (không xóa trong P4).
