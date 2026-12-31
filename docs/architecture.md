# Kiến trúc hệ thống

Vue SPA (5173) → ASP.NET Core API (5080) qua REST/JSON + JWT → EF Core 8 → SQL Server. Front-end không truy cập DB trực tiếp. Swagger chỉ Development.

## Backend
- `Program.cs`: DI (`LoanService` scoped), JWT + handler 401/403 JSON, CORS theo config, `ErrorMiddleware` log phía server + trả `INTERNAL_ERROR` không lộ chi tiết, `MigrateAsync` + seed khi khởi động.
- `Services/LoanService.cs`: toàn bộ nghiệp vụ mượn/phạt — `CheckEligibilityAsync`, `ExpireOverduePickupsAsync` (lazy), tính quá hạn theo ngày lịch VN (`OverdueDaysCalc`), `ToDto`, tạo Notification/AuditLog, sinh LoanCode.
- Controllers tách theo resource: Auth, Books(+Categories/BookCopies/Dashboard), Loans, Fines, Notifications. DTOs trong `DTOs/Dtos.cs`, không lộ PasswordHash.

## State machine & tính nhất quán
PendingApproval (chưa gán copy) → ApprovedWaitingPickup (copy Reserved, PickupDeadline 48h) → Borrowed (copy Borrowed, DueDate +14 ngày) → Returned (copy Available/Repair, có thể kèm Fine). Rejected/Cancelled nhả copy. Overdue suy diễn từ Borrowed+DueDate quá khứ (giờ hiển thị/đếm); seed P1 còn 1 bản ghi lưu Overdue được chuẩn hóa khi xử lý.
Mọi chuyển trạng thái trong transaction; duyệt dùng Serializable + conditional update `Available→Reserved` nên hai thủ thư không gán trùng bản sao cuối; trả phiếu đã Returned bị từ chối rõ ràng (không phạt/thông báo trùng).
Hết hạn lấy sách: `ExpireOverduePickupsAsync` chạy đầu các API loans/dashboard — chọn lazy thay vì background service để đơn giản và kiểm chứng được bằng HTTP.

## Phạt & thông báo/nhật ký
OverdueDays = ngày lịch VN giữa DueDate và ngày trả (trả trong ngày hạn = 0). Amount = days × LoanRule.DailyFine tại thời điểm trả, lưu DailyRate+Amount trên Fine. Đóng phạt: Librarian/Admin ghi nhận (method+note); miễn phạt: Admin + lý do bắt buộc. Mỗi sự kiện ghi AuditLog và Notification cho sinh viên (duyệt, từ chối, lấy, hủy, gia hạn, trả/có phạt, đóng/miễn phạt, hết hạn lấy).

## Frontend
api/http.js (axios+JWT, format dd/MM/yyyy & tiền), stores/auth, router guard theo role, NotificationBell (dropdown + unread badge, poll 30s), views theo feature. Dialog Vuetify cho mọi luồng chính (không prompt/alert). StatusChip map màu ngữ nghĩa dùng chung cho copy/loan/fine.

## P3 — Reservation queue, reader management, responsive UI, tests

- **ReservationService** (`Services/ReservationService.cs`): eligibility đặt trước (chỉ khi hết sách, không trùng loan/reservation đang hoạt động, tài khoản active, thẻ còn hạn, không quá hạn/phạt chưa đóng, quota = active loans + ReadyForPickup), tạo Waiting (QueuePosition theo CreatedAt FIFO), lazy expiration `ExpireReadyAsync` ở đầu các API loans/reservations/dashboard, `AssignCopyToNextWaitingAsync` khi trả/hủy/hết hạn, pickup chuyển thành Loan Borrowed + Fulfilled trong transaction. LoanService nay đếm cả ReadyForPickup vào quota và ưu tiên queue khi duyệt mượn thường; gia hạn bị chặn khi có Waiting/ReadyForPickup của người khác (`RESERVATION_EXISTS`).
- **UsersController**: Librarian/Admin quản lý bạn đọc; Librarian chỉ tạo/sửa/khóa/mở khóa/đặt lại mật khẩu cho Student, Admin tạo được Librarian/Admin và đổi role. Mật khẩu tạm chỉ trả 1 lần trong response tạo/đặt lại (course-demo flow, đã ghi trong README), lưu bằng PasswordHasher. Mọi thay đổi ghi AuditLog (không chứa mật khẩu).
- **Dashboard vận hành**: thẻ khẩn cấp (quá hạn, phạt chưa đóng, đặt trước chờ lấy) liên kết list đã lọc; LoanRule hiển thị thứ cấp, đọc từ `GET /dashboard/loan-rule`.
- **Frontend responsive**: drawer temporary + nút menu khi <960px (`useDisplay mdAndUp`), bảng bọc `overflow-x-auto` với min-width cột, `VnDateInput` hiển thị dd/MM/yyyy (v-model ISO yyyy-MM-dd), `roleLabel`/status/payment-method map tiếng Việt, `fmtMoney` chống NaN/format trùng, StaffReturns đọc DailyFine từ LoanRule API, route-level lazy loading (`() => import(...)`) nên production build tách chunk theo view (chunk chính còn lớn do Vuetify — đã ghi nhận).
- **Tests**: `backend/LibrarySystem.Api.Tests` xUnit + EF InMemory, 15 tests deterministic (gồm 7 test P4 cho import/reports/lost/settings), không cần SQL Server/network. Lệnh: `dotnet test backend/LibrarySystem.Api.Tests/LibrarySystem.Api.Tests.csproj`.


## P4 — Import, reports, lost/damaged, settings, audit, demo safety
- **ImportService** (`Services/ImportService.cs`, ClosedXML 0.104.2 MIT): parse `.xlsx` (sheet đầu, header theo mẫu) và `.csv` (phân tách `,`/`;` tự nhận, có BOM), chuẩn hóa header không dấu, validate từng dòng, preview thuần đọc; commit: mỗi dòng hợp lệ trong transaction riêng theo ngữ nghĩa nhập-hợp-lệ/bỏ-dòng-lỗi, không ghi file upload, audit `BookImport`. 3 mode CreateOnly/UpdateByIsbn/AddCopies; duplicate ISBN/copy-code trong file và DB đều thành lỗi dòng.
- **ReportService** (`Services/ReportService.cs`): tổng hợp thật theo khoảng ngày: loans-by-month (đăng ký/duyệt/lấy/trả/trả quá hạn), overdue hiện tại (ước tính theo DailyFine hiện hành), fines theo tháng×status×ChargeType, inventory theo danh mục (Available/Borrowed/Reserved/Repair/Lost/Damaged/Withdrawn), top books/readers, reservations. Export dùng lại đúng query đã lọc (`ToCsv`/`ToExcel` ClosedXML), ghi audit `ReportExport`.
- **Lost/damaged trong LoanService/LoansController**: `Outcome` Normal/Damaged/Lost khi trả; Lost đóng phiếu `Lost` + copy `Lost`; Damaged phiếu `Returned` + copy `Damaged`; bồi thường = số nhập hoặc `Book.ReplacementPrice`; phạt quá hạn vẫn tính riêng `ChargeType=Overdue`. `POST /book-copies/{id}/found` (CopyFound) trả copy về kệ, không xóa lịch sử bồi thường. Copy Lost/Damaged không bao giờ vào luồng gán reservation.
- **LoanRule settings**: `AdminController PUT /admin/loan-rule` validate miền giá trị, audit cũ→mới; áp dụng tương lai (phiếu cũ giữ DueDate, Fine cũ giữ DailyRate/Amount đã lưu). StaffReturns nay khởi tạo `dailyFine=null`, chỉ hiển thị preview khi API trả DailyFine thật; lỗi tải rule hiện alert đỏ thay vì âm thầm dùng 5.000đ.
- **AuditLogsController**: lọc actor/action/entityType/keyword/from/to + phân trang + export; chỉ Librarian/Admin ở server, summary không chứa secret.
- **DemoService**: snapshot counts dùng chung cho dashboard/settings; cleanup-smoke xóa có kiểm soát theo pattern smoke đã đánh dấu + báo cáo trước/sau; reset toàn bộ chỉ Development + Admin + confirmation phrase. Seed vẫn idempotent.
- **Frontend**: 4 view mới ImportBooksView/ReportsView/SettingsView/AuditLogsView (lazy route), StaffReturns thêm outcome+bồi thường, StaffLoans nút báo mất, BookDetail eligibility dạng checklist gọn (xanh/đỏ theo mục, không khối cam lớn khi đủ điều kiện), StaffFines/MyFines hiển thị ChargeType.
