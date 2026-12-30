# CONTEXT.md — Trạng thái hiện tại sau P2

> Đọc sau `AGENTS.md`, trước `prompt.md`. File tạm thời — xóa ở cleanup cuối.

## Sản phẩm

Website quản lý thư viện trường đại học (topic 20) — Đại học Đại Nam. Vue 3 SPA ↔ ASP.NET Core 8 API ↔ EF Core 8 ↔ SQL Server (`.\TRANHIEP` / `LibraryDb`).

## Đã triển khai

- **P1**: nền tảng, JWT 3 vai trò, seed, catalog tìm/lọc/phân trang, quản lý sách/bản sao, dashboard đếm thật.
- **P2** (hiện tại): luồng mượn/trả/phạt đầy đủ — đăng ký → kiểm tra điều kiện → duyệt/từ chối → lấy sách → gia hạn/hủy → trả + tính phạt → đóng/miễn phạt → thông báo + nhật ký kiểm toán. Hết hạn lấy sách tự động (lazy expiration).

## Kiến trúc & thư mục

- `backend/LibrarySystem.Api/`: `Program.cs` (DI, Swagger chỉ Development, middleware lỗi không lộ chi tiết), `Models/Entities.cs`, `Data/AppDbContext.cs` + `SeedData.cs`, `DTOs/Dtos.cs`, `Services/LoanService.cs` (nghiệp vụ mượn/phạt), `Controllers/` tách theo resource: `Auth`, `Books` (+Categories/BookCopies/Dashboard), `Loans`, `Fines`, `Notifications`.
- `frontend/src/`: `api/http.js` (axios, format ngày/tiền, map nhãn trạng thái), `stores/auth.js`, `router/index.js`, `components/` (BookCover, StatusChip, NotificationBell), `views/`: Login, Catalog, BookDetail, Profile, MyLoans, MyFines, Notifications, Dashboard, Manage, StaffLoans (pending/all), StaffReturns, StaffFines.
- JSON PascalCase thống nhất. Lỗi: `{code, message, details}`.

## Thực thể DB & quan hệ

User 1–n Loan/Fine/Reservation/Notification · Category 1–n Book · Book 1–n BookCopy · BookCopy 1–n Loan · Loan 1–n Fine. FK Restrict, unique: Username, ISBN, CopyCode, LoanCode, Category Slug.
P2 thêm: `Loan.BookId` (nullable, đầu sách đăng ký), `Loan.Note`, `Loan.Reason`, `Fine.WaivedById`. Migration `20261230151105_P2BorrowingWorkflow`.

## LoanRule (singleton trong DB)

MaxBooks=5, LoanDays=14, RenewalDays=7, MaxRenewals=1, PickupWindowHours=48, DailyFine=5000đ, BlockOnOverdue=true, BlockOnUnpaidFine=true.

## State machine

`PendingApproval → ApprovedWaitingPickup → Borrowed → Returned`; `Rejected` (lý do bắt buộc); `Cancelled` (sinh viên hủy hoặc hết hạn lấy). **Overdue là trạng thái suy diễn** từ Borrowed + DueDate quá khứ (ngày lịch VN) cho hiển thị/đếm; một bản ghi seed P1 còn lưu `Overdue` — backend chuẩn hóa khi xử lý. Bản sao: duyệt mới gán cụ thể (→Reserved), lấy →Borrowed, trả →Available (hư/mất →Repair), hủy/từ chối/hết hạn →Available.

## API (P2)

Sinh viên: `POST /api/loans/register`, `GET /api/loans/eligibility?bookId=`, `GET /api/loans/my`, `GET /api/loans/my/{id}`, `POST /api/loans/my/{id}/cancel|renew`, `GET /api/fines/my`, `GET /api/notifications/my`, `POST /api/notifications/my/{id}/read`, `POST /api/notifications/my/read-all`, `GET /api/notifications/my/unread-count`.
Nhân viên: `GET /api/loans` (status/keyword/date/overdueOnly), `GET /api/loans/{id}`, `POST /api/loans/{id}/approve|reject|pickup`, `POST /api/loans/return`, `GET /api/fines`, `POST /api/fines/{id}/pay`, `POST /api/fines/{id}/waive` (Admin), `GET /api/dashboard/summary` (thêm ApprovedWaitingPickup, ReturnsToday).

## Routes FE

`/login` · `/catalog` · `/books/:id` · `/profile` · `/my-loans` · `/my-fines` · `/notifications` · `/dashboard` (staff) · `/manage` (staff) · `/staff/loans/pending` · `/staff/loans` · `/staff/returns` · `/staff/fines`.

## Tài khoản demo

Sinh viên `1871020223/123456` (Trần Đại Hiệp) · Thủ thư `thuthu/123456` · Admin `admin/123456`. Sinh viên seed bị chặn mượn (quá hạn + phạt 10.000đ chưa đóng) để minh họa điều kiện.

## Quyết định kỹ thuật

- Phạt theo **ngày lịch VN** (trả trong ngày hạn = 0 ngày); lưu `DailyRate`/`Amount` trên Fine.
- Duyệt trong transaction Serializable + conditional update bản sao (chống gán trùng).
- Hết hạn lấy sách: lazy expiration đầu các API liên quan (không background service).
- Miễn phạt: chỉ Admin. Đóng phạt ghi nhận tại quầy (không thanh toán online).

## Hạn chế đã biết

Chưa đặt trước/queue UI (chỉ có check chặn gia hạn khi tồn tại reservation Waiting), chưa import Excel, chưa báo cáo nâng cao, chưa quản lý người dùng mở rộng. `frontend/README.md` đã thay nội dung scaffold. Vẫn còn log tạm ở thư mục gốc bị gitignore (`*.log`).

## Chạy

```powershell
dotnet ef database update --project backend/LibrarySystem.Api --startup-project backend/LibrarySystem.Api
$env:ASPNETCORE_ENVIRONMENT="Development"; $env:ASPNETCORE_URLS="http://localhost:5080"
dotnet run --project backend/LibrarySystem.Api   # API 5080, Swagger /swagger (Development)
cd frontend; npm install; npm run dev            # FE 5173 (strictPort)
```

## Phase tiếp theo khuyến nghị

P3: đặt trước (reservation queue + thông báo khi có sách), import Excel đầu sách/bản sao, báo cáo thống kê, quản lý người dùng; sau đó cleanup xóa AGENTS/CONTEXT/prompt/REPORT.
