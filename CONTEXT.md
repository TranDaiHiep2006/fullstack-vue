# CONTEXT.md — Trạng thái hiện tại sau P3

> Đọc sau `AGENTS.md`, trước `prompt.md`. File tạm thời — xóa ở cleanup cuối.

## Sản phẩm

Website quản lý thư viện trường đại học (topic 20) — Đại học Đại Nam. Vue 3 SPA ↔ ASP.NET Core 8 API ↔ EF Core 8 ↔ SQL Server (`.\TRANHIEP` / `LibraryDb`).

## Đã triển khai

- **P1**: nền tảng, JWT 3 vai trò, seed, catalog tìm/lọc/phân trang, quản lý sách/bản sao, dashboard đếm thật.
- **P2**: luồng mượn/trả/phạt đầy đủ — đăng ký → kiểm tra điều kiện → duyệt/từ chối → lấy sách → gia hạn/hủy → trả + tính phạt → đóng/miễn phạt → thông báo + nhật ký kiểm toán. Hết hạn lấy sách tự động (lazy expiration).
- **P3** (hiện tại): sửa toàn bộ lỗi hiển thị P2 + đặt trước FIFO end-to-end + quản lý bạn đọc + automated tests xUnit (8 tests PASS). Chi tiết `REPORT.md`.

## Kiến trúc & thư mục

- `backend/LibrarySystem.Api/`: `Program.cs` (DI, Swagger chỉ Development, middleware lỗi không lộ chi tiết), `Models/Entities.cs`, `Data/AppDbContext.cs` + `SeedData.cs`, `DTOs/Dtos.cs`, `Services/LoanService.cs` (mượn/phạt/quota/queue-priority/duyệt chống gán trùng) + `Services/ReservationService.cs` (FIFO, lazy expiry, gán bản sao cho người chờ đầu, pickup→loan), `Controllers/`: Auth, Books (+Categories/BookCopies/Dashboard), Loans, Fines, Notifications, Reservations, Users.
- `backend/LibrarySystem.Api.Tests/`: xUnit + EF InMemory — `dotnet test backend/LibrarySystem.Api.Tests/LibrarySystem.Api.Tests.csproj` → 8/8 passed.
- `frontend/src/`: `api/http.js` (axios, fmtMoney chống NaN, role/status label tiếng Việt), `components/` (BookCover, StatusChip, NotificationBell, VnDateInput dd/MM/yyyy↔ISO), `views/`: Login, Catalog, BookDetail, Profile, MyLoans, MyFines, Notifications, MyReservations, Dashboard (vận hành), Manage, StaffLoans, StaffReturns, StaffFines, StaffReservations, Readers. Router lazy-load từng view; drawer responsive (<960px temporary + menu button), bảng bọc overflow-x-auto min-width.
- JSON PascalCase thống nhất. Lỗi: `{code, message, details}`.

## Thực thể DB & quan hệ

User 1–n Loan/Fine/Reservation/Notification · Category 1–n Book · Book 1–n BookCopy · BookCopy 1–n Loan/Reservation(khi Ready) · Loan 1–n Fine · Reservation → Loan khi Fulfilled. FK Restrict; unique: Username, ISBN, CopyCode, LoanCode, Category Slug.
P2: `Loan.BookId/Note/Reason`, `Fine.WaivedById`. P3 migration `20261230171815_P3ReservationsAndReaderManagement`: Reservation thêm BookCopyId/PickupDeadline/FulfilledAt/LoanId/Reason/QueuePosition + trạng thái Waiting/ReadyForPickup/Fulfilled/Cancelled/Expired; User thêm LockReason.

## LoanRule (singleton trong DB)

MaxBooks=5, LoanDays=14, RenewalDays=7, MaxRenewals=1, PickupWindowHours=48, DailyFine=5000đ, BlockOnOverdue=true, BlockOnUnpaidFine=true.

## State machine

Loan: `PendingApproval → ApprovedWaitingPickup → Borrowed → Returned`; `Rejected`; `Cancelled`. Overdue suy diễn từ Borrowed + DueDate quá khứ (ngày lịch VN). Bản sao: duyệt gán (→Reserved), lấy →Borrowed, trả →Available (hư/mất →Repair), hủy/từ chối/hết hạn →Available hoặc chuyển người đặt trước tiếp theo.
Reservation: `Waiting → ReadyForPickup` (gán bản sao, deadline = now + PickupWindowHours) `→ Fulfilled` (tạo Loan Borrowed) / `Cancelled` / `Expired` (lazy); hủy/hết hạn Ready → nhả cho người Waiting đầu tiên hoặc Available.

## API (P3 chính)

Sinh viên: loans register/eligibility/my/cancel/renew, fines/my, notifications/my, reservations eligibility/create/my/my-cancel.
Nhân viên: loans list/approve/reject/pickup/return, fines list/pay/waive(Admin), dashboard/summary + dashboard/loan-rule, reservations list/cancel/pickup, users list/detail/create/update/lock/unlock/reset-password (Librarian chỉ Student; Admin mọi role). Chi tiết `docs/api.md`.

## Routes FE

`/login` · `/catalog` · `/books/:id` · `/profile` · `/my-loans` · `/my-fines` · `/my-reservations` · `/notifications` · `/dashboard` · `/manage` · `/staff/loans/pending` · `/staff/loans` · `/staff/returns` · `/staff/fines` · `/staff/reservations` · `/staff/readers` (staff routes sau `/staff/*` đều cần Librarian/Admin).

## Tài khoản demo

Sinh viên `1871020223/123456` (bị chặn mượn: quá hạn + phạt 10.000đ) · Thủ thư `thuthu/123456` · Admin `admin/123456` · Sinh viên khóa demo `1871020999` (đã khóa thẻ, không đăng nhập được). Mật khẩu tạm tạo/đặt lại chỉ hiển thị 1 lần (course-demo flow).

## Quyết định kỹ thuật

- Phạt theo ngày lịch VN; lưu DailyRate/Amount trên Fine; StaffReturns preview đọc DailyFine từ `/dashboard/loan-rule`.
- Quota tính cả ReadyForPickup; duyệt mượn thường không vượt queue; gia hạn bị chặn khi có Waiting/Ready của người khác.
- Hết hạn lấy (loan pickup + reservation ready): lazy expiration đầu các API liên quan.
- Mật khẩu tạm hiển thị đúng 1 lần ở response/UI; server chỉ lưu PasswordHasher; không audit mật khẩu thô.
- Route lazy loading; chunk Vuetify vẫn >500kB (ghi nhận, không chặn tính năng).

## Hạn chế đã biết

Chưa import Excel, chưa báo cáo nâng cao/export, chưa thanh toán phạt online (ghi nhận tại quầy), chưa xử lý mất sách đầy đủ. Mật khẩu tạm 1-lần-hiển-thị là lựa chọn course-demo có tài liệu. DB máy dev có thêm dữ liệu smoke P3 đánh dấu rõ “P3 Smoke/P3 Renew” + tài khoản test đã khóa — counts trong REPORT.md §6.

## Chạy

```powershell
dotnet ef database update --project backend/LibrarySystem.Api --startup-project backend/LibrarySystem.Api
$env:ASPNETCORE_ENVIRONMENT="Development"; $env:ASPNETCORE_URLS="http://localhost:5080"
dotnet run --project backend/LibrarySystem.Api   # 5080, Swagger /swagger (Development)
dotnet test backend/LibrarySystem.Api.Tests/LibrarySystem.Api.Tests.csproj
cd frontend; npm install; npm run dev            # 5173 (strictPort)
```

## Phase tiếp theo khuyến nghị

Cleanup cuối: xóa AGENTS.md/CONTEXT.md/prompt.md/REPORT.md; trước đó tùy chọn import Excel + báo cáo tháng nếu còn thời gian và prompt phase yêu cầu.
