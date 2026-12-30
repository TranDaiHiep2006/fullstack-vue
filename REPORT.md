# REPORT — Phase P2: Borrowing, Return and Overdue Fine Workflow

## 1. Phase and summary
P2 hoàn thành luồng mượn/trả/phạt bắt buộc end-to-end trên nền P1 (commit `14816bf`): sinh viên đăng ký mượn với kiểm tra đủ điều kiện theo `LoanRule` từ DB (hiển thị lý do chặn trước khi gửi), thủ thư duyệt/từ chối (gán bản sao cụ thể khi duyệt), xác nhận lấy sách thành phiếu Borrowed (+14 ngày), sinh viên hủy đăng ký chờ duyệt và gia hạn 1 lần (+7 ngày), xử lý trả theo mã phiếu/mã bản sao kèm tính phạt quá hạn theo ngày lịch Việt Nam (lưu DailyRate/Amount lịch sử), ghi nhận đóng phạt tại quầy và miễn phạt chỉ Admin kèm lý do, thông báo + AuditLog cho mọi sự kiện, tự động hủy phiếu chờ lấy quá 48 giờ (lazy expiration), dashboard/availability nhất quán sau mỗi chuyển đổi. Đồng thời sửa toàn bộ vấn đề P1 liệt kê trong prompt (xem §3). Không giả lập đặt trước/import Excel/báo cáo/thanh toán online.

## 2. Environment and versions
- OS Windows 11 build 26300, PowerShell; workspace `D:\TRANDAIHIEP`, repo `TranDaiHiep2006/fullstack-vue`, branch `main`.
- .NET SDK 10.0.400 build target net8.0; EF Core 8.0.11 (ef tools 8.0.0); SQL Server `.\TRANHIEP`, DB `LibraryDb`.
- Node v24.18.0, npm 11.16.0; Vite 8.4.6, Vue 3, Vuetify 4.4.2, Pinia 4.1.1, Axios 1.23.0.
- Backend cổng 5080 (Development), frontend dev 5173.

## 3. P1 issues fixed
1. **AGENTS.md/CONTEXT.md**: đã tạo mới, concise, không trùng lặp (đọc lần lượt AGENTS→CONTEXT→prompt).
2. **Screenshots**: đã chụp và lưu 12 ảnh vào `docs/screenshots/p2/` (mục §13) — P1 chưa có ảnh nào.
3. **Vite dev OOM**: chẩn đoán thật — khi chạy lại, `npm run dev` ready trong 386–754ms và HTTP 200; lần "panic/OOM" ở P1 thực chất do cổng 5173 đã bị tiến trình Vite cũ chiếm (vite tự chuyển 5174). Đã thêm `strictPort: true` để lần sau báo lỗi rõ ràng thay vì âm thầm đổi cổng. Production build vẫn pass. (Tiến trình nền cũ bị dừng bằng taskkill trong lúc kiểm tra được ghi nhận là hành động chủ động, không phải crash mới.)
4. **Code compressed**: `dotnet format` backend (0 warning); tách `Controllers.cs` (115 dòng nén) thành Auth/Books/Loans/Fines/Notifications; thêm `Services/LoanService.cs`; format toàn bộ frontend views/components/stores/plugins (Catalog, Login, Profile, Manage, BookDetail, Dashboard đều viết lại dạng readable). SeedData giữ cấu trúc mảng dữ liệu (chấp nhận được) nhưng SeedLoans viết lại rõ ràng.
5. **prompt() sửa bản sao**: thay bằng dialog sửa bản sao (kệ/tình trạng/trạng thái) trong ManageView; toàn bộ luồng chính dùng Vuetify dialog.
6. **Lộ exception**: ErrorMiddleware nay log server-side, trả `{code:INTERNAL_ERROR, message chung}` — đã kiểm chứng không còn `ex.Message` trong response.
7. **Swagger**: chỉ `UseSwagger/UseSwaggerUI` khi Development.
8. **Scaffold thừa**: xóa `frontend/public/icons.svg` (không tham chiếu), `frontend/.vscode/`; thay `frontend/README.md` bằng ghi chú project thật.
9. **Seed counts**: đã truy vấn DB trực tiếp sau khi dọn test data (§6) và phân biệt rõ seeded vs test-created (test đã xóa sạch).

## 4. What was implemented
Backend: `LoanService` (eligibility 8 mục, đếm active, quá hạn suy diễn theo ngày lịch VN, lazy pickup expiry, sinh LoanCode, DTO mapping, notification/audit helpers); `LoansController` (register/my/cancel/renew/eligibility + staff list/approve/reject/pickup/return trong transaction; approve Serializable + conditional update gán copy); `FinesController` (my/staff list, pay, waive Admin-only); `NotificationsController` (my, unread-count, read, read-all); Auth/Books giữ hành vi P1 nhưng format lại; Dashboard thêm ApprovedWaitingPickup + ReturnsToday và đếm overdue suy diễn; migration `P2BorrowingWorkflow`.
Frontend: BookDetail có eligibility checklist (điểm đạt/chưa + lý do), nút đăng ký khóa khi không đủ điều kiện, dialog đăng ký, link My Loans; MyLoans (tabs Tất cả/Chờ duyệt/Chờ lấy/Đang mượn/Quá hạn/Đã trả/Từ chối-Hủy, hạn trả/còn/ngày quá hạn, dialog hủy/gia hạn có điều kiện); MyFines (bảng + dialog biên lai breakdown, tổng chưa đóng, ghi rõ đóng tại quầy); Notifications (trang + NotificationBell dropdown badge ở topbar, đánh dấu đã đọc); Profile cập nhật tóm tắt + cảnh báo chặn; StaffLoans (queue pending/approved + quản lý tất cả, lọc keyword/status/date/overdue, duyệt/từ chối dialog lý do bắt buộc, xác nhận lấy); StaffReturns (tra mã phiếu/copy → preview + biên lai phạt dự kiến → xác nhận, điều kiện/ghi chú); StaffFines (lọc, dialog thu tiền, dialog miễn phạt Admin); Dashboard (8 thẻ + danh sách việc cần xử lý + bảng LoanRule); App shell thêm nav P2 + bell; Manage dùng dialog sửa bản sao.

## 5. Files/folders created or changed
- Mới: `AGENTS.md`, `CONTEXT.md`, `docs/api.md`, `docs/screenshots/p2/*.png` (12), `backend/.../Controllers/{Auth,Books,Loans,Fines,Notifications}Controller.cs`, `backend/.../Services/LoanService.cs`, migration `20261230151105_P2BorrowingWorkflow(.Designer).cs`, `frontend/src/components/NotificationBell.vue`, `frontend/src/views/{MyLoans,MyFines,Notifications,StaffLoans,StaffReturns,StaffFines}View.vue`.
- Sửa: `Models/Entities.cs`, `Data/AppDbContext.cs`, `Data/SeedData.cs` (SeedLoans theo thiết kế P2), `DTOs/Dtos.cs`, `Program.cs`, snapshot; frontend `App.vue`, `api/http.js`, `router/index.js`, `components/StatusChip.vue`, `components/BookCover.vue`, `stores/auth.js`, `plugins/vuetify.js`, `main.js`, `style.css`, views Login/Catalog/BookDetail/Profile/Dashboard/Manage, `vite.config.js`, `frontend/README.md`; `README.md`, `docs/architecture.md`, `docs/database.md`, `REPORT.md`, `prompt.md` (bản P2 do chủ repo cung cấp).
- Xóa: `Controllers/Controllers.cs` (đã tách), `frontend/public/icons.svg`, `frontend/.vscode/extensions.json`. Log tạm ở gốc thư mục bị gitignore `*.log` (không commit); một số file log cũ còn trên đĩa local nhưng không tracked.

## 6. Database/schema changes and seed state (exact counts)
Migration P2: thêm `Loans.BookId` (nullable, FK Restrict + index), `Loans.Note`, `Loans.Reason`; `Fines.WaivedById`; `Loans.BookCopyId` thành nullable (PendingApproval chưa gán bản sao). Đã `dotnet ef database update` thành công. Backfill: gán BookId cho 5 phiếu seed cũ từ BookCopy; đặt BookCopyId=NULL cho 2 phiếu PendingApproval seed (đúng thiết kế: chỉ gán khi duyệt).
Số đếm cuối (truy vấn SQL trực tiếp sau khi xóa toàn bộ test data ở §12): Books **61**, BookCopies **212** (Available **151**), Users **33**, Categories **8**, Loans **5** (Borrowed 2, Overdue lưu trữ 1, PendingApproval 2), Fines **1** Unpaid 10.000đ (sinh viên demo `1871020223`), Notifications **1**, AuditLogs **0**, LoanRules **1**. Đây là seeded state; mọi bản ghi tạo trong smoke test (loans PM202612001–005, fines 2–3, notifications/audit của sinh viên test) đã xóa sạch trước khi đếm — xem §12. Lưu ý trung thực: DB máy này còn giữ 1 đầu sách/bản sao thừa từ smoke test P1 (61/212 thay vì 60/211 của seed thuần trên DB mới) — P1 report đã ghi; trên DB trống seed mới sẽ là 60 đầu sách. Một phiếu seed mẫu vẫn lưu Status=`Overdue` từ P1 (backend chuẩn hóa thành Borrowed khi xử lý, DisplayStatus suy diễn Overdue).

## 7. API endpoints implemented
Xem `docs/api.md`. Tóm tắt: Student — POST `/loans/register`, GET `/loans/eligibility`, GET `/loans/my[/{id}]`, POST `/loans/my/{id}/cancel|renew`, GET `/fines/my`, GET `/notifications/my[/unread-count]`, POST `/notifications/my/{id}/read`, POST `/notifications/my/read-all`. Staff — GET `/loans`, GET `/loans/{id}`, POST `/loans/{id}/approve|reject|pickup`, POST `/loans/return`, GET `/fines`, POST `/fines/{id}/pay`, POST `/fines/{id}/waive` (Admin). Dashboard mở rộng trường. Lỗi ổn định: NOT_ELIGIBLE, INVALID_STATE, RENEWAL_LIMIT, ALREADY_OVERDUE, ALREADY_RETURNED, COPY_CONFLICT, NO_AVAILABLE_COPY, DUPLICATE_TITLE… kèm message tiếng Việt.

## 8. Front-end screens implemented
`/login`, `/catalog`, `/books/:id` (eligibility + đăng ký), `/my-loans`, `/my-fines`, `/notifications` (+bell), `/profile`, `/dashboard`, `/manage` (dialog sửa copy), `/staff/loans/pending`, `/staff/loans`, `/staff/returns`, `/staff/fines`. Responsive: sidebar cố định 224px như P1; bảng cuộn ngang khi hẹp (Vuetify mặc định) — chưa kiểm tra kỹ trên mobile thật (hạn chế §14).

## 9. Business-rule and state-transition details
LoanRule từ DB (5 cuốn/14 ngày/gia hạn 1×+7/48h/5.000đ/chặn quá hạn+phạt). Eligibility kiểm cả khi đăng ký lẫn khi duyệt: tài khoản active, thẻ còn hạn, quota, không quá hạn, không phạt chưa đóng, không trùng đầu sách (kể cả dữ liệu seed cũ chưa có BookId qua BookCopy), sách đang lưu hành + còn bản sao Available. Đăng ký không giữ bản sao; duyệt gán copy Available đầu tiên → Reserved (Serializable + conditional update chống gán trùng); lấy → Borrowed + DueDate=now+LoanDays; hủy/từ chối/hết hạn 48h nhả copy. Gia hạn: chỉ Borrowed chưa quá hạn, chưa đủ renewal, không phạt/quá hạn khác, không reservation Waiting của người khác; DueDate mới = cũ + RenewalDays. Trả: ngày lịch VN (trả đúng ngày hạn = 0), amount=days×DailyFine hiện tại, lưu trên Fine; 0 ngày không tạo fine; trả lại lần hai → ALREADY_RETURNED. Overdue suy diễn (Borrowed+DueDate<{
today VN}) cho DisplayStatus/dashboard/my-loans tab Overdue. Notification: approved/rejected/pickup/renewed/returned(+fine)/fine paid/waived/pickup expired. AuditLog cho register/approve/reject/pickup/cancel/renew/return/pay/waive/expired.

## 10. How to run locally
```powershell
dotnet ef database update --project backend/LibrarySystem.Api --startup-project backend/LibrarySystem.Api
$env:ASPNETCORE_ENVIRONMENT="Development"; $env:ASPNETCORE_URLS="http://localhost:5080"
dotnet run --project backend/LibrarySystem.Api   # 5080
cd frontend; npm install; npm run dev            # 5173
```
Cần `appsettings.Development.json` (connection + JWT key) như README; frontend mặc định gọi `http://localhost:5080/api`.

## 11. Demo accounts
Sinh viên `1871020223/123456` Trần Đại Hiệp (seed bị chặn mượn: 5 phiếu chiếm quota, 1 quá hạn, phạt 10.000đ — dùng để minh họa eligibility) · Thủ thư `thuthu/123456` · Admin `admin/123456`.

## 12. Verification commands and actual results
Đã chạy thật trên máy này 30/12/2026:
- `dotnet format` + `dotnet build` → **Build succeeded, 0 warning/error**.
- `dotnet ef migrations add P2BorrowingWorkflow` + `database update` → Done (ALTER Loans/Fines + FK/index).
- `npm run build` → **✓ built** (chỉ cảnh báo chunk >500kB như P1). `npm run dev` → Vite ready 386ms, HTTP 200 tại 5173 (strictPort). Backend `dotnet run` → listening 5080, `/api/health` ok.
- **HTTP smoke test (Python/urllib, token thật) — 22/22 PASS** cho luồng chính dùng sinh viên eligible `1871020001`: demo bị chặn đúng lý do (quota/overdue/unpaid); register 201 PendingApproval không có CopyCode; đăng ký trùng → 400 NOT_ELIGIBLE; student approve → 403; librarian approve → ApprovedWaitingPickup + copy `0521-C01` Reserved (đối chiếu GET book detail); pickup → Borrowed có DueDate; renew +7 ngày (`RenewalCount=1`), renew lần hai → 400 RENEWAL_LIMIT; sinh viên khác xem phiếu → 404; trả đúng hạn → fine 0, copy Available; luồng 2 (book 2) approve+pickup; cancel pending → Cancelled; reject kèm lý do → Rejected; notifications tạo đủ loại; dashboard chứa Pending/ApprovedWaiting/Overdue/ReturnsToday; student dashboard → 403.
- **Fine flow (PASS hết)**: đặt DueDate của loan2 lùi 3 ngày bằng SQL (dữ liệu test, đã dọn) → return cho **OverdueDays=3, FineAmount=15.000đ (=3×5.000)**, FineId hợp lệ; return lần nữa → 400 ALREADY_RETURNED (không nhân đôi); `/fines/my` thấy Unpaid 15.000đ; student pay → 403; librarian waive → 403 (chỉ Admin); librarian pay → Paid; pay lần hai → 400 INVALID_STATE; danh sách phạt của student cập nhật Paid. Lượt waive riêng: DueDate lùi 2 ngày → fine 10.000đ, waive không lý do → 400 validation, Admin waive kèm lý do → Waived.
- Chưa thêm automated test project (thời gian phase): thay bằng smoke test HTTP thật ở trên (script tạm ngoài repo, không commit) + đối chiếu DB. Đây là hạn chế được nêu rõ (§14).
- **Dọn test data**: xóa Loans Id≥6 (PM202612001–005), Fines của các loan đó, Notifications của sinh viên test, toàn bộ AuditLogs phát sinh, khôi phục Condition `Tốt` cho 2 bản sao đã dùng; counts cuối ở §6. Không còn bản ghi test nào trong DB.
- Kiểm tra lỗi: response 500 dùng message chung, không chứa exception text (đã đọc code + chạy các luồng lỗi 400/403 đều trả code/message tiếng Việt như trên).

## 13. Screenshots/visual-check notes
Đã mở trình duyệt thật (IDE browser), đăng nhập student `1871020223` rồi librarian `thuthu`, chụp và lưu vào `docs/screenshots/p2/`: `p2-00-login.png`, `p2-01-catalog-student.png`, `p2-02-book-detail-blocked.png` (checklist chặn mượn hiển thị đúng khi demo bị khóa), `p2-03-my-loans.png`, `p2-04-my-fines.png`, `p2-05-notifications.png`, `p2-06-profile.png`, `p2-07-dashboard.png`, `p2-08-staff-pending.png`, `p2-09-staff-returns.png`, `p2-10-staff-fines.png`, `p2-11-manage.png`. Snapshot accessibility của mọi màn đều load đúng dữ liệu thật (catalog 61 đầu sách, dashboard số khớp API, queue có nút Duyệt/Từ chối, trả sách có ô mã phiếu/bản sao). Không thấy lỗi console/render chặn luồng; ảnh chụp trước khi dọn test data nên dashboard trong ảnh có thể khác counts cuối ở §6 (đã ghi rõ). Model không xem được pixel ảnh trong tool result nên đánh giá thị giác dựa trên snapshot + file ảnh đã lưu — chủ repo nên mở thư mục để xác nhận trực quan cuối cùng.

## 14. Known limitations, unfinished items and risks
- Reservation queue UI/ngày hết hạn lấy chủ động bằng background job chưa làm (P2: lazy expiration + check chặn gia hạn; thông báo hết hạn lấy có tạo khi lazy chạy).
- Chưa import Excel, báo cáo nâng cao, quản lý người dùng, xử lý mất sách đầy đủ (Lost chỉ ở enum), thanh toán phạt online (đã ghi rõ tại quầy).
- Chưa có automated test project; bằng chứng kiểm chứng là build + HTTP smoke ở §12.
- MyLoans tab "Từ chối/Đã hủy" gộp hiển thị phía client với phân trang giới hạn 20/trạng thái — đủ dùng cho quy mô đồ án nhưng chưa phải pagination server hoàn hảo.
- StaffReturns preview tra cứu qua `GET /loans?keyword=` rồi khớp exact mã ở client; nhập mã thường vẫn đúng, nhưng nhiều kết quả trùng keyword có thể phải lọc thêm.
- DB máy dev còn 1 book/copy thừa từ P1 smoke (61/212); seed trên DB mới = 60/211.
- JWT localStorage 8h như P1; chưa code-split frontend (chunk >500kB warning).

## 15. Recommended next phase
P3: đặt trước reservation (UI + queue + thông báo khi có bản sao trả về + chặn duyệt vượt queue), import Excel đầu sách/bản sao, báo cáo thống kê theo tháng, quản lý người dùng (khóa/mở thẻ, cấp lại thẻ), thêm automated tests cho LoanService (eligibility/fine/renewal) bằng xUnit + EF InMemory, rồi mới cleanup xóa AGENTS/CONTEXT/prompt/REPORT.

## 16. Commit hash and push result
- Commit (một commit P2 trên `main`): `feat: implement borrowing return and fine workflow (P2)` — hash đầy đủ xem `git log -1` và phần kết quả push ở bản tóm tắt cuối phiên (hash được gán lúc commit, file này nằm trong cùng commit).
- Push tới `origin` (https://github.com/TranDaiHiep2006/fullstack-vue.git) từ nhánh `main`; không amend, không force-push. Kết quả push cụ thể (thành công hay lỗi auth) được báo trung thực trong tin nhắn cuối của phiên kèm hash — nếu credential manager chặn, chạy `gh auth login` rồi `git push origin main`.
