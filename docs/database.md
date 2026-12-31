# Cơ sở dữ liệu (P3, gồm P2)

EF Core 8 + SQL Server, migrations: `InitialP1`, `20261230151105_P2BorrowingWorkflow` (thêm `Loans.BookId` FK Restrict + index, `Loans.Note`, `Loans.Reason`, `Fines.WaivedById`; `Loans.BookCopyId` chuyển nullable). Seed idempotent khi khởi động.

## Thực thể
- **User**: Username unique, Role Student/Librarian/Admin, thẻ (CardIssuedAt/ExpiresAt), IsActive.
- **Category** (Slug unique) 1–n **Book** (ISBN unique, IsActive soft-delete) 1–n **BookCopy** (CopyCode unique; Status: Available/Borrowed/Reserved/Repair/Lost/Damaged/Withdrawn).
- **Loan**: LoanCode unique, StudentId, BookId nullable (đầu sách đăng ký), BookCopyId nullable (chỉ gán khi duyệt), RegistrationDate, ApprovedDate/By, PickupDeadline, BorrowDate, DueDate, ReturnDate, RenewalCount, Note, Reason, Status ∈ PendingApproval/ApprovedWaitingPickup/Borrowed/Returned/Overdue(lưu trữ seed cũ)/Rejected/Cancelled/Lost. Hiển thị Overdue suy diễn.
- **Fine**: LoanId, StudentId, OverdueDays, DailyRate, Amount (lịch sử tại thời điểm trả), Reason, Status Unpaid/Paid/Waived, PaidDate, PaymentMethod, CollectedById, WaivedById, Note.
- **Reservation**: StudentId, BookId, QueuePosition, Status Waiting/... (P2 chỉ dùng để chặn gia hạn; UI đặt trước ở phase sau).
- **Notification**: UserId, Type, Title, Message, RelatedEntity/Id, IsRead.
- **LoanRule** singleton: MaxBooks 5, LoanDays 14, RenewalDays 7, MaxRenewals 1, PickupWindowHours 48, DailyFine 5000, BlockOnOverdue/BlockOnUnpaidFine true.
- **AuditLog**: ActorUserId, Action, EntityType/Id, Summary.

FK Restrict giữ lịch sử mượn khi xóa đầu sách (soft-delete nếu có lịch sử).

## Trạng thái thực tế sau P2 verification (đã dọn test data, truy vấn trực tiếp DB)
Books 61 · BookCopies 212 (Available 151) · Users 33 · Categories 8 · Loans 5 (Borrowed 2, Overdue lưu trữ 1, PendingApproval 2) · Fines 1 (Unpaid 10.000đ của sinh viên demo) · Notifications 1 · AuditLogs 0 · LoanRules 1.
Seed P1 sửa theo thiết kế P2: PendingApproval không gán BookCopyId; phiếu quá hạn mẫu lưu Borrowed với DueDate quá khứ (overdue suy diễn) — trên DB hiện tại phiếu mẫu đó vẫn mang giá trị Overdue lưu trữ từ P1 và được backend chuẩn hóa khi đọc/xử lý.

## P3 — Reservations & reader management
Migration `20261230171815_P3ReservationsAndReaderManagement` (đã apply vào `LibraryDb` trên `\.TRANHIEP`).

- **Reservation** (trước đây chỉ là placeholder chặn gia hạn): thêm `BookCopyId` (nullable, gán khi ReadyForPickup), `PickupDeadline`, `FulfilledAt`, `LoanId` (phiếu tạo khi lấy sách), `Reason` (hủy/hết hạn), `QueuePosition` (FIFO theo CreatedAt). Status ∈ Waiting/ReadyForPickup/Fulfilled/Cancelled/Expired. FK: Student→User, Book→Book, BookCopy→BookCopy, Loan→Loan (Restrict).
- **User**: thêm `LockReason` (lý do khóa thẻ gần nhất). IsActive=false = khóa thẻ: không đăng nhập/đăng ký/đặt trước/gia hạn; phiếu/phạt cũ vẫn hiển thị, trả sách/đóng phạt vẫn xử lý.
- Seed idempotent: sinh viên bị khóa demo `1871020999` (Bùi Văn Khóa, LockReason rõ ràng). Lượt đặt trước mẫu chỉ tạo trên DB khi còn dữ liệu phù hợp lúc seed lần đầu. Counts sau seed sạch (database mới): Books 61 · BookCopies 212 · Categories 8 · Users 34 (31 bạn đọc đang hoạt động + 1 đã khóa + thủ thư + quản trị) · Loans 5 (3 Borrowed gồm 1 quá hạn dẫn xuất, 2 PendingApproval) · Fines 1 (Unpaid 10.000đ).

Quy tắc quota: số lượng tính quota của LoanService = phiếu đang hoạt động (ApprovedWaitingPickup/Borrowed/Overdue) + reservation ReadyForPickup, so với `LoanRule.MaxBooks`.


## P4 — ImportReportsLostBook
Migration `20261230225912_P4ImportReportsLostBook` (đã apply):
- **Book**: thêm `ReplacementPrice` decimal nullable (VNĐ) — giá thay thế khi mất sách; null thì thủ thư nhập tiền bồi thường trực tiếp khi xử lý.
- **Fine**: thêm `ChargeType` ∈ `Overdue` (mặc định, tương thích cũ) / `LostBook` / `DamagedBook`; `DailyRate=0` cho bồi thường để tách bạch với phạt quá hạn.
- **Loan.Status**: thêm nhánh `Lost` (phiếu đóng khi báo mất). Copy status đã có sẵn `Lost`/`Damaged` được dùng nhất quán.
- Không thêm bảng mới: import dùng lại Book/BookCopy/Category + AuditLog(`BookImport`); export báo cáo ghi `ReportExport`; không lưu file upload.
- Counts thống nhất sau P4 (DB dev): TotalTitles=ActiveTitles=61, TotalCopies=212, AvailableCopies=148, TotalAccounts=34, ActiveReaders=31, LockedAccounts=1, Categories=8, ActiveLoans=3 (PendingApprovals=2), OverdueLoans=1, UnpaidFines=1 (10.000đ). Định nghĩa: TotalTitlesAll cũng 61 (chưa soft-delete); TotalUsers cũ trên dashboard nay đồng bộ về TotalAccounts.
