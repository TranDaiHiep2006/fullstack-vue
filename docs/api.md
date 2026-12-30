# API (P2)

Base: `http://localhost:5080/api` · Auth: JWT Bearer · JSON PascalCase · Lỗi: `{code, message, details}` (message tiếng Việt an toàn, không lộ exception).

## Auth / Catalog (P1, giữ nguyên)
- `POST /auth/login`, `GET /auth/me`, `POST /auth/change-password` (Authorize)
- `GET /books` (keyword, categoryId, language, availability, year, sort, page, pageSize), `GET /books/{id}` (AllowAnonymous)
- `POST /books`, `PUT /books/{id}`, `POST /books/{id}/copies`, `PUT /book-copies/{id}` (Librarian/Admin); `DELETE /books/{id}` (Admin)
- `GET /categories` (AllowAnonymous), `GET /health`

## Sinh viên (Student)
- `POST /loans/register` body `{BookId, Note?}` → 201 `LoanDto` (PendingApproval, chưa gán bản sao). Lỗi: `NOT_ELIGIBLE` (kèm lý do kiểm tra đầu tiên), `NOT_FOUND`.
- `GET /loans/eligibility?bookId=` → `{Eligible, Checks[{Code,Label,Passed,Detail}], ActiveCount, MaxBooks, HasOverdue, HasUnpaidFine, UnpaidFineTotal, CardExpiresAt}`. Kiểm tra: ACCOUNT_ACTIVE, CARD_VALID, QUOTA, NO_OVERDUE, NO_UNPAID_FINE, NO_DUPLICATE_TITLE, BOOK_ACTIVE, HAS_AVAILABLE_COPY.
- `GET /loans/my?status=&page=&pageSize=` (status: PendingApproval/ApprovedWaitingPickup/Borrowed/Overdue/Returned/Rejected/Cancelled/Active), `GET /loans/my/{id}` (chỉ của mình, khác → 404).
- `POST /loans/my/{id}/cancel` — chỉ PendingApproval/ApprovedWaitingPickup; nhả bản sao Reserved.
- `POST /loans/my/{id}/renew` — Borrowed, chưa quá hạn, chưa quá MaxRenewals, không phạt chưa đóng/quá hạn khác, không có reservation Waiting của người khác. Lỗi: `INVALID_STATE/ALREADY_OVERDUE/RENEWAL_LIMIT/UNPAID_FINE/HAS_OVERDUE/RESERVATION_EXISTS`.
- `GET /fines/my?status=&page=&pageSize=` — breakdown: OverdueDays, DailyRate, Amount, DueDate, ReturnDate.
- `GET /notifications/my`, `GET /notifications/my/unread-count`, `POST /notifications/my/{id}/read`, `POST /notifications/my/read-all`.

## Thủ thư/Admin (Librarian, Admin)
- `GET /loans?status=&keyword=&from=&to=&overdueOnly=&page=&pageSize=`, `GET /loans/{id}`.
- `POST /loans/{id}/approve` — re-check eligibility + conditional update gán copy Available→Reserved (Serializable). Lỗi: `NOT_ELIGIBLE/DUPLICATE_TITLE/NO_AVAILABLE_COPY/COPY_CONFLICT/INVALID_STATE`.
- `POST /loans/{id}/reject` body `{Reason}` bắt buộc (model validation 400 nếu trống).
- `POST /loans/{id}/pickup` — ApprovedWaitingPickup→Borrowed, DueDate = hôm nay + LoanDays.
- `POST /loans/return` body `{LoanCode|CopyCode, Condition?, Note?}` → `ReturnResultDto{Loan, OverdueDays, DailyRate, FineAmount, FineId, Message}`. Trả lại phiếu đã Returned → `ALREADY_RETURNED` (không phạt trùng). Trả trong ngày hạn (VN) = 0 ngày.
- `GET /fines?status=&keyword=&from=&to=`
- `POST /fines/{id}/pay` body `{PaymentMethod?, Note?}` (Librarian/Admin).
- `POST /fines/{id}/waive` body `{Reason}` bắt buộc — **chỉ Admin**.
- `GET /dashboard/summary` — TotalTitles, TotalCopies, AvailableCopies, ActiveLoans, PendingApprovals, ApprovedWaitingPickup, OverdueLoans (suy diễn), UnpaidFines, UnpaidFineAmount, ReturnsToday, TotalUsers, TotalCategories.

## Mã lỗi ổn định
`UNAUTHORIZED`(401) · `FORBIDDEN`(403) · `INVALID_CREDENTIALS`(401) · `NOT_FOUND`(404) · `VALIDATION_ERROR` · `NOT_ELIGIBLE` · `INVALID_STATE` · `DUPLICATE_ISBN/COPY_CODE/TITLE` · `RENEWAL_LIMIT` · `ALREADY_OVERDUE` · `ALREADY_RETURNED` · `COPY_CONFLICT` · `INTERNAL_ERROR`(500, message chung).

Ví dụ đăng ký:
```http
POST /api/loans/register
{"BookId": 8, "Note": "Cần cho môn học"}
→ 201 {"Id":6,"LoanCode":"PM202612001","Status":"PendingApproval","CopyCode":null,...}
```
