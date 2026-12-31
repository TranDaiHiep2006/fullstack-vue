# API (P3, gồm P2)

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

## P3 — Reservations (Student + Librarian/Admin)
- `GET /reservations/eligibility?bookId=` (Student) → `{CanReserve, QueueLength, WaitingCount, ReadyCount, MyReservationStatus, MyQueuePosition, Checks[{Code,Label,Passed,Detail}]}`. Chỉ đặt trước khi hết sách (AvailableCopies=0); lỗi ổn định: `NOT_ELIGIBLE`, `ALREADY_RESERVED`, `BOOK_AVAILABLE` (còn sách — hãy mượn thường), `NOT_FOUND`.
- `POST /reservations` (Student) body `{BookId}` → 201 ReservationDto (Waiting, QueuePosition).
- `GET /reservations/my?status=&page=&pageSize=` (Student, chỉ của mình).
- `POST /reservations/my/{id}/cancel` (Student) — Waiting/ReadyForPickup; hủy Ready nhả bản sao cho người tiếp theo hoặc về Available.
- `GET /reservations?status=&keyword=&bookId=&page=&pageSize=` (Librarian/Admin).
- `POST /reservations/{id}/cancel` (Librarian/Admin) body `{Reason}` bắt buộc.
- `POST /reservations/{id}/pickup` (Librarian/Admin) — ReadyForPickup → tạo Loan Borrowed (DueDate theo LoanRule), reservation Fulfilled, copy Borrowed; gọi lại → 400 `INVALID_STATE` (không trùng phiếu).
- Book DTOs bổ sung: `ReservationCount`, `WaitingReservations`, `ReadyReservations`. Dashboard summary bổ sung `WaitingReservations`, `ReadyReservations`. `GET /dashboard/loan-rule` (staff) trả LoanRule hiện hành để UI hiển thị đơn giá phạt/cửa sổ lấy sách đúng số từ DB.
- Chuỗi thông báo: ReservationCreated / ReservationReady / ReservationCancelled / ReservationExpired / ReservationFulfilled.

## P3 — Users / readers (Librarian/Admin; Student → 403 FORBIDDEN)
- `GET /users?keyword=&role=&status=active|locked&faculty=&classCode=&page=&pageSize=` → UserDto kèm ActiveLoanCount, UnpaidFineCount/Total.
- `GET /users/{id}` → `{User, ActiveLoans, PendingLoans, ActiveReservations, UnpaidFines, RecentFines, OverdueCount, TotalLoans}`.
- `POST /users` — Librarian chỉ tạo Student; Admin tạo mọi role (Librarian tạo Admin → 403 `FORBIDDEN`). Response `UserCreatedResponse{User, TemporaryPassword}`: mật khẩu tạm chỉ hiển thị 1 lần (course-demo flow), server lưu hash.
- `PUT /users/{id}` — hồ sơ/thẻ (FullName, Email, ClassCode, Faculty, Phone, CardIssuedAt, CardExpiresAt, Role, IsActive); Librarian không đổi role của staff/khác Student.
- `POST /users/{id}/lock` body `{Reason}` bắt buộc; `POST /users/{id}/unlock` body `{Reason?}`.
- `POST /users/{id}/reset-password` body `{TemporaryPassword}` — Admin mọi tài khoản; Librarian chỉ Student. Response chỉ chứa mật khẩu tạm lần này.
- Không xóa user: khóa thẻ (IsActive=false, LockReason) thay thế.

## Ví dụ P3
```http
POST /api/reservations
{"BookId": 63}
→ 201 {"Id":1,"Status":"Waiting","QueuePosition":1,"QueueLength":1,...}

POST /api/reservations/2/pickup   (librarian)
→ 200 LoanDto {"Status":"Borrowed","DueDate":"..."}
```


## P4 — Import / Reports / Lost-Damaged / LoanRule / Audit / Demo (Librarian/Admin unless noted)
### Excel import (`/import`, Librarian/Admin)
- `GET /import/template` → `mau-import-sach.xlsx` (ClosedXML 0.104.2 MIT; cột: Tiêu đề, Tác giả, ISBN, Danh mục, Nhà xuất bản, Năm xuất bản, Ngôn ngữ, Số trang, Mô tả, Vị trí kệ, Mã bản sao, Số lượng bản sao, Tình trạng bản sao, Giá thay thế (VNĐ)) + sheet ghi chú.
- `POST /import/preview` multipart `{file (.xlsx/.csv, ≤5MB), mode=CreateOnly|UpdateByIsbn|AddCopies, createCategory}` → `{Mode,FileName,TotalRows,ValidRows,InvalidRows,CreateTitles,UpdateTitles,AddCopiesTitles,CreateCategories,Rows[{RowNumber,Title,Author,Isbn,Category,...,Status,Action,Errors[{Field,Message}],Warnings}]}`. Không ghi DB.
- `POST /import/commit` cùng form → `{CreatedTitles,UpdatedTitles,CreatedCopies,CreatedCategories,SkippedRows,Errors[]}`. Transaction: nhập dòng hợp lệ, bỏ qua dòng lỗi (không tạo bản sao dở); file không lưu trên server; audit `BookImport`. Validate: bắt buộc Tiêu đề/Tác giả/ISBN/Danh mục, ISBN 10/13 ký tự, năm 1900–2100, số trang >0, danh mục tồn tại (trừ khi createCategory), ISBN/copy code trùng trong file và DB.
### Reports (`/reports`, Librarian/Admin; Student 403)
- `GET /reports/loans-by-month?from&to`, `GET /reports/overdue[?format=csv|xlsx]` (không format → JSON), `GET /reports/fines?from&to`, `GET /reports/fines/export?format=`, `GET /reports/inventory?categoryId`, `GET /reports/inventory/export`, `GET /reports/loans/export`, `GET /reports/top-books?from&to&take`, `GET /reports/top-readers?from&to&take`, `GET /reports/reservations?from&to`. Export ghi audit `ReportExport`; filename an toàn, đúng content-type.
### Lost/damaged
- `POST /loans/return` bổ sung `{Outcome: Normal|Damaged|Lost, CompensationAmount?}`: Lost → Loan `Lost`, copy `Lost`, Fine `ChargeType=LostBook` (số tiền nhập hoặc `Book.ReplacementPrice`); Damaged → Loan `Returned`, copy `Damaged`, Fine `DamagedBook` riêng với phạt quá hạn `Overdue`. Chỉ xử lý phiếu Borrowed (khác → `INVALID_STATE`). Bản sao mất/hư không gán cho reservation.
- `POST /book-copies/{id}/found` body `{Condition?, ShelfLocation?}` → copy về `Available`, audit `CopyFound`; không xóa fine bồi thường (Admin waive nếu cần).
- Fine DTO bổ sung `ChargeType`; Book DTO bổ sung `ReplacementPrice`.
### LoanRule settings (Admin ghi; Librarian/Student đọc qua dashboard/eligibility)
- `GET /admin/loan-rule` (Admin: 200; Librarian PUT → 403), `PUT /admin/loan-rule` validate MaxBooks 1–50, LoanDays 1–365, RenewalDays 0–365, MaxRenewals 0–10, PickupWindowHours 1–720, DailyFine 0–1.000.000 → `VALIDATION_ERROR`; audit `LoanRuleUpdated` (cũ→mới). Chỉ áp dụng tương lai.
### Audit viewer (`/audit-logs`, Librarian/Admin)
- `GET /audit-logs?actorId&action&entityType&keyword&from&to&page&pageSize`, `GET /audit-logs/export?format=csv|xlsx` (tối đa 5000 dòng mới nhất). Không lộ password/token.
### Demo cleanup/reset (Admin, Development only)
- `GET /admin/demo/snapshot` → counts thống nhất. `POST /admin/demo/cleanup-smoke {Confirmation:"CLEAN_SMOKE_DATA"}` chỉ xóa bản ghi smoke theo prefix/pattern, trả Before/After + danh sách đã xóa; sai mã → `CONFIRMATION_REQUIRED` 400; ngoài Development → 403 `FORBIDDEN`. `POST /admin/demo/reset {Confirmation:"RESET_DEMO_DATA"}` xóa dữ liệu nghiệp vụ rồi seed lại (cùng guard).
