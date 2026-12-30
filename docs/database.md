# Cơ sở dữ liệu (P1)

EF Core + SQL Server, migration `InitialP1`. Seed idempotent khi khởi động (kiểm tra `AnyAsync` từng nhóm; phiếu mẫu chỉ seed khi chưa có Loan).

## Thực thể
- **User**: Id, Username (unique), FullName, Email, PasswordHash (ASP.NET Core Identity PasswordHasher), Role (`Student/Librarian/Admin`), ClassCode, Faculty, Phone, CardIssuedAt/CardExpiresAt, IsActive, CreatedAt/UpdatedAt.
- **Category**: Id, Name, Slug (unique), Description, DisplayOrder, IsActive.
- **Book**: Id, Title, Author, Isbn (unique), CategoryId (FK Restrict), Publisher, PublicationYear, Language, PageCount, Description, CoverColor (màu bìa sinh tự động), ShelfLocation, IsActive (soft-delete), timestamps.
- **BookCopy**: Id, BookId, CopyCode (unique), ShelfLocation, Condition, Status ∈ {Available, Borrowed, Reserved, Repair, Lost, Damaged, Withdrawn}.
- **Loan**: Id, LoanCode (unique), StudentId, BookCopyId, RegistrationDate, ApprovedDate/ById, PickupDeadline, BorrowDate, DueDate, ReturnDate, RenewalCount, Status ∈ {PendingApproval, ApprovedWaitingPickup, Borrowed, Returned, Overdue, Cancelled, Rejected, Lost}.
- **Fine**: Id, LoanId, StudentId, OverdueDays, DailyRate, Amount, Reason, Status ∈ {Unpaid, Paid, Waived}, CreatedAt, PaidDate, PaymentMethod, CollectedById, Note.
- **Reservation**: Id, StudentId, BookId, CreatedAt, ExpiryDate, QueuePosition, Status.
- **Notification**: Id, UserId, Type, Title, Message, RelatedEntity/Id, IsRead, CreatedAt.
- **LoanRule** (singleton cấu hình): MaxBooks=5, LoanDays=14, RenewalDays=7, MaxRenewals=1, PickupWindowHours=48, DailyFine=5000, BlockOnOverdue=true, BlockOnUnpaidFine=true. Mọi magic number mượn/phạt ở phase sau phải đọc từ bảng này.
- **AuditLog**: Id, ActorUserId, Action, EntityType/Id, Summary, CreatedAt.

## Quan hệ
User 1–n Loan/Fine/Reservation/Notification; Category 1–n Book; Book 1–n BookCopy; BookCopy 1–n Loan; Loan 1–n Fine. FK dùng Restrict để không mất lịch sử khi xoá.

## Seed mẫu (đếm được, kiểm chứng qua API)
- 8 danh mục; 60 đầu sách seed (61 gồm 1 sách tạo trong smoke test rồi đã xoá — xem REPORT); mỗi sách 2–5 bản sao → tổng ~211 bản sao seed, đa số Available, có Borrowed/Repair/Withdrawn.
- 33 user đang active: 3 tài khoản demo + 30 sinh viên.
- Loan/Fine mẫu cho sinh viên demo: 2 Borrowed, 1 Overdue + phạt chưa đóng 10.000đ (2 ngày × 5.000đ), 2 PendingApproval.
- LoanRule mặc định như trên.
