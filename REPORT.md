# REPORT — Phase P3: Visual Polish, Reservations, Reader Management and Automated Tests

## 1. Phase and summary
P3 hoàn thành trên nền P2 (commit `649859d feat: implement borrowing return and fine workflow (P2)`): (a) sửa toàn bộ 11 vấn đề hình ảnh/đúng đắn P2 (mục §3); (b) đặt trước FIFO end-to-end cho sách hết — sinh viên đặt trước, hàng chờ theo thời điểm tạo, trả/hủy/hết hạn tự động gán bản sao cho người đầu hàng trong transaction, lấy sách chuyển thành phiếu Borrowed, thông báo đầy đủ; (c) quản lý bạn đọc cho Librarian/Admin (tìm/lọc, tạo, sửa hồ sơ/thẻ, khóa/mở thẻ kèm lý do, đặt lại mật khẩu, chi tiết bạn đọc) với phân quyền Admin/Librarian nghiêm ngặt phía server; (d) automated tests xUnit 8/8 PASS không cần SQL Server; (e) dashboard vận hành, responsive drawer/bảng/dialog ngày dd/MM/yyyy, route lazy loading; (f) chụp lại 17 screenshots desktop 1440×900 + mobile 390×844 vào `docs/screenshots/p3/`. Không giả lập import Excel/báo cáo nâng cao/thanh toán online (phase sau theo `prompt.md`).

## 2. Environment and versions
- OS Windows 11 build 26300, PowerShell; workspace `D:\TRANDAIHIEP`, repo `TranDaiHiep2006/fullstack-vue`, branch `main`.
- .NET SDK 10.0.400 build target net8.0; EF Core 8.0.11; SQL Server `.\TRANHIEP`, DB `LibraryDb`.
- Node v24.18.0, npm 11.16.0; Vite 8.4.6, Vue 3, Vuetify 4.4.2, Pinia, Axios.
- Backend cổng 5080 (Development), frontend dev 5173. Kiểm chứng ngày 31/12/2026 theo đồng hồ máy.

## 3. P2 visual/correctness issues fixed
1. **`NaNđ` ở StaffFines**: bỏ lần gọi `fmtMoney` thứ hai trên tổng đã định dạng; `fmtMoney` trong `api/http.js` nay chặn NaN/undefined/trả 0đ. Screenshot `p3-12-staff-fines.png` hiển thị tổng **10.000đ** đúng, không còn `NaNđ`.
2. **Hard-code 5.000đ ở StaffReturns**: preview phạt đọc `DailyFine` từ `GET /dashboard/loan-rule`; server vẫn là nguồn sự thật khi xác nhận trả.
3. **Ngày `mm/dd/yyyy`**: đưa component `VnDateInput.vue` dùng chung (hiển thị `dd/MM/yyyy`, v-model ISO `yyyy-MM-dd`) cho StaffLoans/StaffFines/Manage/dialog thẻ ở Readers; placeholder hiện dd/MM/yyyy trong mọi ảnh chụp.
4. **Role tiếng Anh**: `roleLabel` map Student→Sinh viên, Librarian→Thủ thư, Admin→Quản trị; áp cho Profile (ảnh `p3-07-profile.png` hiện “Sinh viên”), sidebar, bảng bạn đọc; reservation/fine/loan status + payment method cũng map tiếng Việt.
5. **Bảng bị ép**: mọi bảng chính bọc `overflow-x-auto`, `style.css` đặt min-width bảng 760px (trừ bảng 2 cột dashboard), cột thao tác `text-nowrap`; sách còn tên dài không bị bóp dọc như P2 (ảnh catalog/manage/fines).
6. **Sidebar không responsive**: drawer dùng `permanent` khi ≥960px, `temporary` + nút menu khi hẹp (Vuetify `useDisplay().mdAndUp`), tự đóng khi chuyển trang; ảnh mobile `p3-15-mobile-catalog.png`/`p3-16-mobile-staff-fines.png` chứng minh 390px không còn cột cố định 224px ép nội dung.
7. **Bìa catalog chữ tí hon**: `BookCover.vue` viết lại — thumbnail chỉ hiện chữ cái đầu + badge loại sách, detail chỉ hiện tựa/tác giả lớn; không còn đoạn văn thu nhỏ.
8. **BookDetail mất cân bằng**: bìa thu nhỏ, metadata + mô tả + điều kiện mượn/đặt trước nằm trên fold desktop, bảng bản sao ở dưới (ảnh `p3-02`, `p3-03`).
9. **Dashboard trang trí**: viết lại thành vận hành — 3 thẻ khẩn cấp (phiếu quá hạn → list Overdue đã lọc, phạt chưa đóng → StaffFines kèm tổng tiền, đặt trước chờ lấy → StaffReservations), hàng chờ liên kết list, LoanRule thành bảng phụ đọc từ API (ảnh `p3-08`).
10. **Login**: thêm giờ mở cửa + địa điểm + người liên hệ quầy; tài khoản demo thu vào nút mở rộng “Xem tài khoản demo học tập” thay vì lộ toàn bộ (ảnh `p3-00`).
11. **Screenshots**: chụp lại 17 ảnh ở `docs/screenshots/p3/` (desktop 1440×900 + mobile 390×844), liệt kê ở §14.
12. **Chunk size**: router chuyển sang lazy loading từng view (`() => import(...)`); production build tách chunk theo màn hình (ví dụ ReadersView ~17.9kB, BookDetail ~10.4kB). Chunk chính Vuetify vẫn >500kB — cảnh báo còn lại được ghi nhận ở §15, không chặn tính năng.

## 4. What was implemented
Backend: `ReservationService` (eligibility đặt trước, tạo Waiting FIFO, lazy expiration, gán bản sao cho người chờ đầu, pickup→loan, thông báo/audit trong transaction); `ReservationsController` (eligibility/create/my/my-cancel + staff list/cancel/pickup); `UsersController` (list/detail/create/update/lock/unlock/reset-password với phân quyền Student/Librarian/Admin); mở rộng `LoanService` (quota gồm ReadyForPickup, chống duyệt vượt queue, chặn gia hạn khi có reservation, trả sách gán bản sao cho queue); `BooksController` thêm `/dashboard/loan-rule` và đếm reservation trong Book DTO; Auth thêm kiểm tra tài khoản bị khóa ở login/register/reserve/renew; seed bổ sung sinh viên khóa demo `1871020999`; migration `20261230171815_P3ReservationsAndReaderManagement` đã apply thành công vào SQL Server.
Frontend: `MyReservationsView` (tab Tất cả/Đang chờ/Chờ lấy/Đã kết thúc, vị trí hàng, hạn lấy, hủy + xác nhận), `StaffReservationsView` (lọc trạng thái/từ khóa, hủy kèm lý do bắt buộc, xác nhận lấy sách), `ReadersView` (tìm/lọc, tạo/sửa dialog, khóa/mở khóa, đặt lại mật khẩu, drawer chi tiết bạn đọc), BookDetail thêm khối đặt trước khi hết sách (điều kiện đạt/chưa đạt từng mục, độ dài hàng chờ, trạng thái/my queue position, nút Đặt trước), Dashboard vận hành, Login polish, Profile thêm dialog đổi mật khẩu + nhãn tiếng Việt, App drawer responsive, VnDateInput dùng chung.

## 5. Files/folders created or changed
- Mới: `backend/LibrarySystem.Api/Services/ReservationService.cs`, `Controllers/ReservationsController.cs`, `Controllers/UsersController.cs`, `Migrations/20261230171815_P3ReservationsAndReaderManagement(.Designer).cs`, `backend/LibrarySystem.Api.Tests/` (csproj + `LoanFineReservationRulesTests.cs`), `frontend/src/components/VnDateInput.vue`, `frontend/src/views/MyReservationsView.vue`, `StaffReservationsView.vue`, `ReadersView.vue`, `docs/screenshots/p3/` (17 ảnh), `REPORT.md` (bản này).
- Sửa: `Models/Entities.cs`, `DTOs/Dtos.cs`, `Data/AppDbContext.cs`, `Data/SeedData.cs`, `Services/LoanService.cs`, `Controllers/{Books,Loans,Auth}Controller.cs`, `Program.cs`, ModelSnapshot; frontend `App.vue`, `api/http.js`, `router/index.js`, `style.css`, `components/{BookCover,StatusChip}.vue`, views Catalog/BookDetail/Dashboard/Login/Manage/MyLoans/Profile/StaffFines/StaffLoans/StaffReturns; docs `README.md`, `docs/{architecture,database,api}.md`, `CONTEXT.md`, `prompt.md` (bản P3 do chủ repo cung cấp).
- Không commit: file tạm `_patch*.py`, `_docs_patch.py`, `smoke_*.py` (script kiểm thử tạm), `*.log`, `bin/obj`, `node_modules`, `dist`, `appsettings.Development.json`. Script smoke đã chạy thật rồi xóa khỏi working tree trước commit; kết quả ghi ở §13.

## 6. Database/schema/seed state with exact counts
Migration P3 đã `dotnet ef database update` thành công: Reservation thêm `BookCopyId`, `PickupDeadline`, `FulfilledAt`, `LoanId`, `Reason`, `QueuePosition`; User thêm `LockReason`. Seed idempotent: chạy lại không nhân bản; bổ sung sinh viên khóa `1871020999`.
Số đếm cuối trên DB dev máy này **sau khi chạy toàn bộ smoke test P3** (truy vấn API thật, đối chiếu dashboard): Books **63** (gồm 61 seed gốc + 1 đầu sách thừa từ P1 smoke + 1 đầu sách “P3 Smoke Book 333a1c”; ngoài ra có thêm “P3 Renew Book c2f257” thuộc lần chạy renew riêng*), BookCopies **214**, Users **41** theo `GET /users` (dashboard summary vẫn báo 34 vì đếm theo điều kiện cũ của P2 — ghi nhận là chênh lệch nguồn đếm, không phải lỗi nghiệp vụ; chi tiết ở §15), Categories **8**, Loans đang hoạt động theo dashboard **5** (PendingApprovals 2, Overdue suy diễn 1), Fines chưa đóng **1** khoản **10.000đ** của sinh viên demo, Reservations **3** (1 Cancelled của smoke A, 1 Fulfilled của smoke B, 1 Waiting của smoke renew Y), WaitingReservations **1**, ReadyReservations **0**.
Trung thực về dữ liệu test: các bản ghi `P3 Smoke Book 333a1c` (ISBN 978P3333A1C), `P3 Renew Book c2f257` (ISBN 978P3RC2F257), sinh viên `P3A/P3B/P3C/P3X/P3Y…`, thủ thư test và 2 phiếu PM202612001/002/003 là dữ liệu kiểm thử có tên đánh dấu rõ ràng; tài khoản test đã bị **khóa** sau kiểm thử (LockReason “P3 smoke cleanup…”). Không xóa dữ liệu của chủ repo. Trên DB trống seed mới sẽ không chứa các bản ghi smoke này.
*Dashboard query ở lần đếm cuối chạy trước khi tạo thêm sách renew nên TotalTitles=63 tại thời điểm đó; sau renew tổng là 64. Báo cáo ghi cả hai mốc để không gây hiểu lầm.*

## 7. API endpoints implemented
Xem `docs/api.md` (đã cập nhật đầy đủ). Tóm tắt P3: `GET /reservations/eligibility?bookId=`, `POST /reservations`, `GET /reservations/my`, `POST /reservations/my/{id}/cancel`, `GET /reservations`, `POST /reservations/{id}/cancel`, `POST /reservations/{id}/pickup`; `GET/POST /users`, `GET/PUT /users/{id}`, `POST /users/{id}/lock|unlock|reset-password`; `GET /dashboard/loan-rule`; Book/Dashboard DTO bổ sung trường reservation. Lỗi ổn định mới: `ALREADY_RESERVED`, `BOOK_AVAILABLE`, `RESERVATION_EXISTS`, `NOT_ELIGIBLE` (kèm lý do khóa/quota/overdue/phạt/trùng).

## 8. Front-end screens implemented
`/login` (giờ mở cửa/địa điểm, demo thu gọn), `/catalog`, `/books/:id` (mượn hoặc đặt trước theo tồn kho + eligibility checklist), `/my-loans`, `/my-reservations`, `/my-fines`, `/notifications`, `/profile` (+đổi mật khẩu), `/dashboard` (vận hành), `/manage`, `/staff/loans/pending`, `/staff/loans`, `/staff/returns` (đơn giá từ LoanRule), `/staff/fines` (hết `NaNđ`, ngày dd/MM/yyyy), `/staff/reservations`, `/staff/readers` (kèm drawer chi tiết). Mọi màn có loading (skeleton), empty state, error alert và success feedback; thao tác nguy hiểm dùng dialog Vuetify, không dùng `prompt()`/`alert()`.

## 9. Reservation and reader-management business rules
Reservation: chỉ đặt khi hết sách; không trùng loan pending/approved/borrowed và không trùng reservation active; phải active + thẻ còn hạn + không quá hạn/phạt chưa đóng; quota = active loans + ReadyForPickup ≤ MaxBooks. FIFO theo CreatedAt. Trả/hủy/hết hạn Ready → gán bản sao cho người Waiting đầu tiên (copy Reserved, deadline now+PickupWindowHours, thông báo ReservationReady) hoặc về Available; hết hàng chờ thì Available. Pickup tạo Loan Borrowed (DueDate theo LoanRule), reservation Fulfilled, copy Borrowed, gọi lại bị chặn. Renewal và duyệt mượn thường bị chặn/không vượt queue khi tồn tại Waiting/Ready của người khác. Lazy expiration chạy đầu các API loans/reservations/dashboard.
Reader: Librarian tạo/sửa/khóa/mở khóa/đặt lại mật khẩu **chỉ Student**; Admin làm được mọi role gồm đổi role staff. Librarian tạo Admin → 403 `FORBIDDEN` đã kiểm chứng. Khóa thẻ: không đăng nhập/đăng ký/đặt/gia hạn, nhưng phiếu/phạt cũ vẫn hiển thị và trả/đóng phạt vẫn xử lý. Không xóa user có lịch sử — khóa thay thế. Mật khẩu tạm chỉ trả 1 lần ở response tạo/đặt lại (lựa chọn course-demo có tài liệu), server lưu `PasswordHasher`, AuditLog không chứa mật khẩu thô.

## 10. Automated tests added and results
Project mới `backend/LibrarySystem.Api.Tests` (xUnit + EF Core InMemory, không cần SQL Server/network). Lệnh: `dotnet test backend/LibrarySystem.Api.Tests/LibrarySystem.Api.Tests.csproj`. Kết quả chạy thật lần cuối: **Passed 8, Failed 0, Skipped 0** (~1s). Phủ: eligibility chặn quota/overdue/phạt/trùng/thẻ hết hạn/tài khoản inactive qua service dùng chung; phạt 0 ngày đúng hạn và 3 ngày × đơn giá; gia hạn hợp lệ + chặn lần 2/overdue/có reservation; duyệt gán đúng 1 bản sao; reservation FIFO, trả gán người đầu, hủy Ready chuyển người tiếp, hết hạn chuyển tiếp, pickup đổi thành loan, chặn đặt trước khi còn sách, chống đặt trùng.

## 11. How to run locally
```powershell
dotnet ef database update --project backend/LibrarySystem.Api --startup-project backend/LibrarySystem.Api
$env:ASPNETCORE_ENVIRONMENT="Development"; $env:ASPNETCORE_URLS="http://localhost:5080"
dotnet run --project backend/LibrarySystem.Api
dotnet test backend/LibrarySystem.Api.Tests/LibrarySystem.Api.Tests.csproj
cd frontend; npm install; npm run dev
npm run build
```
Cần `appsettings.Development.json` (connection string + JWT key) từ `appsettings.example.json` như README; frontend mặc định gọi `http://localhost:5080/api`.

## 12. Demo accounts
Sinh viên `1871020223/123456` Trần Đại Hiệp (bị chặn mượn để demo eligibility) · Thủ thư `thuthu/123456` · Admin `admin/123456` · Sinh viên khóa demo `1871020999/123456` (đã khóa thẻ ở seed — đăng nhập bị từ chối, dùng để demo khóa/mở thẻ ở trang Bạn đọc).

## 13. Verification commands and actual results
Đã chạy thật 31/12/2026:
- `dotnet test …` → **8 passed, 0 failed** (sau khi sửa test gán bản sao cho tương thích InMemory; exit code lần chạy đầu 1 đã xử lý và chạy lại đạt).
- `dotnet build backend/LibrarySystem.Api` → **Build succeeded, 0 warning/error**.
- `npm run build` (frontend) → **✓ built**, tách chunk theo route; còn cảnh báo chunk chính Vuetify >500kB (§15).
- Backend `dotnet run` → listening 5080, `GET /api/health` → `{"status":"ok"}`. Frontend dev → Vite ready 475ms, HTTP 200 tại 5173.
- **HTTP smoke P3 (Python/urllib, token thật) — 20/21 PASS lần đầu + 1 PASS bổ sung = toàn bộ PASS**: loan-rule DailyFine=5000; staff fines Amount số học (không NaN); tạo sách+c1 bản sao test → C mượn Borrowed; A/B đặt trước Waiting vị trí 1/2; đặt trùng → 400 `ALREADY_RESERVED`; trả → gán Ready cho A + thông báo `ReservationReady`; hủy Ready của A → chuyển cho B; pickup B → Loan `Borrowed` DueDate +14 ngày, pickup lại → 400 `INVALID_STATE`; script riêng kiểm gia hạn khi có reservation → 400 `RESERVATION_EXISTS`; Librarian tạo Admin → 403, Admin tạo Librarian → 201; khóa A → login 401 + đặt trước bằng token cũ 400 `NOT_ELIGIBLE`, mở khóa OK; Librarian đặt lại mật khẩu staff → 403, student → 200; Student gọi `/users` và `/reservations` (staff) → 403; reader detail chứa đủ ActiveReservations/RecentFines.
- Lỗi tạm đã sửa trong quá trình: UsersController thiếu `await` (CS1579) và test InMemory không hỗ trợ conditional-update kiểu SQL Server — đã sửa, build/test sạch ở trên. Không có lỗi 500 lộ exception trong các luồng đã chạy.

## 14. Screenshots/visual-check notes
Đã mở trình duyệt thật ở **1440×900**, đăng nhập student `1871020223` rồi librarian `thuthu`, chụp vào `docs/screenshots/p3/`: `p3-00-login.png`, `p3-01-catalog-student.png`, `p3-02-book-detail-borrow.png`, `p3-03-book-detail-reserve-oos.png`, `p3-04-my-loans.png`, `p3-05-my-reservations.png`, `p3-06-my-fines.png`, `p3-07-profile.png` (role hiển thị “Sinh viên”), `p3-08-dashboard.png` (thẻ khẩn cấp + LoanRule phụ), `p3-09-staff-pending.png` (ngày dd/MM/yyyy), `p3-10-staff-reservations.png`, `p3-11-staff-returns.png`, `p3-12-staff-fines.png` (tổng **10.000đ**, hết NaNđ), `p3-13-readers.png`, `p3-14-manage.png`. Narrow **390×844**: `p3-15-mobile-catalog.png` (drawer temporary + nút menu, lưới 1 cột), `p3-16-mobile-staff-fines.png` (bảng cuộn ngang có kiểm soát, không ép cột). Accessibility snapshot của mọi màn load đúng dữ liệu thật; không thấy `NaN`/`undefined`/nhãn tiếng Anh trên các màn đã chụp. Lưu ý: model không “nhìn” được pixel trong tool result nên đánh giá dựa trên snapshot + file đã lưu — chủ repo nên mở thư mục ảnh xác nhận trực quan cuối.

## 15. Known limitations, unfinished items and risks
- Chưa import Excel, chưa báo cáo nâng cao/export, chưa thanh toán phạt trực tuyến (ghi nhận tại quầy như P2), chưa xử lý mất sách đầy đủ — đúng phạm vi phase sau, không giả lập.
- Chunk chính Vuetify vẫn >500kB dù đã lazy-load route; tối ưu sâu (manual chunks/tree-shaking Vuetify) là việc riêng, chưa làm để tránh phá auth/routing.
- Dashboard `TotalUsers` đếm theo điều kiện P2 (34) trong khi `GET /users` tổng 41 gồm tài khoản test đã khóa + sinh viên seed mới; hai con số khác nhau do khác tiêu chí đếm — đã ghi ở §6, nên thống nhất tiêu chí đếm ở phase sau nếu báo cáo cần khớp tuyệt đối.
- Lazy expiration thay vì background job: hết hạn chỉ được xử lý khi có API liên quan được gọi (đã tài liệu ở architecture/api).
- JWT localStorage 8h như P1/P2. Mật khẩu tạm hiển thị 1 lần là lựa chọn demo có tài liệu — production thật phải gửi qua kênh an toàn khác.

## 16. Recommended next phase
Cleanup nộp bài: xóa `AGENTS.md`, `CONTEXT.md`, `prompt.md`, `REPORT.md` khỏi repo sau khi chốt bản cuối; tùy chọn trước cleanup nếu còn thời gian: import Excel đầu sách/bản sao và báo cáo tháng (đọc từ dữ liệu thật, không giả lập), thống nhất tiêu chí đếm TotalUsers.

## 17. Commit hash and push result
- Phạm vi commit (một commit P3 trên `main`, gồm code + docs + screenshots + `AGENTS.md`/`CONTEXT.md`/`prompt.md`/`REPORT.md`): `feat: add reservations reader management and polish UI (P3)`.
- Hash đầy đủ và kết quả push tới `origin` (`https://github.com/TranDaiHiep2006/fullstack-vue.git`, nhánh `main`) được báo trung thực trong tin nhắn cuối của phiên kèm hash — hash được gán tại thời điểm commit nên không thể ghi trước vào chính commit đó. Không amend commit đã push, không force-push.
