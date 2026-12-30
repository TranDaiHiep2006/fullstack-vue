# Cơ sở dữ liệu (P2)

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
