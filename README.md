# Thư viện Đại học Đại Nam — Full-stack Library Management System

Hệ thống quản lý thư viện trường đại học (topic 20 — đồ án cá nhân full-stack). Ứng dụng gồm: tìm kiếm/duyệt sách, đăng ký mượn, duyệt/từ chối, lấy sách, gia hạn, trả sách, tính và thu phạt quá hạn, đặt trước FIFO cho sách hết, quản lý bạn đọc, nhập sách từ Excel/CSV, báo cáo và xuất file, xử lý sách mất/hư hỏng, cài đặt quy tắc mượn (LoanRule), nhật ký kiểm toán, thông báo cho bạn đọc.

## Công nghệ

- Front-end: Vue 3 (Composition API, `<script setup>`), Vite 8, Vue Router, Pinia, Axios, **Vuetify 4.4.2**, Material Design Icons, font Be Vietnam Pro.
- Back-end: ASP.NET Core Web API (.NET 8 LTS — SDK 10.0.400 trên máy dev, target `net8.0`), Entity Framework Core 8.0.11 + SQL Server, JWT Bearer (8 giờ), `PasswordHasher<User>` (không lưu mật khẩu thô), Swagger/OpenAPI (chỉ bật ở Development).
- Excel: ClosedXML 0.104.2 (MIT) cho mẫu nhập và xuất `.xlsx`; không chạy macro, file tải lên không được lưu trên máy chủ.

## Yêu cầu

- .NET SDK 8+ (`dotnet --version`)
- Node 20+ và npm (`node --version`, `npm --version`)
- SQL Server đang chạy (bản quyền: instance mặc định `.\SQLEXPRESS`, hoặc instance khác — chỉ cần cập nhật connection string bên dưới). Kiểm chứng trên máy dev: SQL Server instance `.\TRANHIEP`, .NET SDK 10.0.400, Node v24.18.0 / npm 11.16.0.

## Cài đặt từ bản sao sạch (clean clone) — làm đúng thứ tự này

### 1. Tạo cấu hình back-end (bắt buộc — file này không nằm trong git)

Sao chép mẫu rồi sửa connection string và JWT key của bạn:

```powershell
Copy-Item backend/LibrarySystem.Api/appsettings.example.json backend/LibrarySystem.Api/appsettings.Development.json
```

Mở `backend/LibrarySystem.Api/appsettings.Development.json` và đặt:

- `ConnectionStrings:DefaultConnection` — ví dụ `Server=.\SQLEXPRESS;Database=LibraryDb;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False` (đổi tên instance và tên database nếu cần; database chưa tồn tại cũng được — bước migrate bên dưới sẽ tạo).
- `Jwt:Key` — chuỗi ngẫu nhiên dài **ít nhất 32 ký tự**, không dùng giá trị mẫu.
- Giữ nguyên `Jwt:Issuer`, `Jwt:Audience`, `Cors:AllowedOrigins` như file mẫu (`http://localhost:5173`).

> Tùy chọn thay thế: đặt biến môi trường `ConnectionStrings__DefaultConnection` và `Jwt__Key` thay vì tạo file trên. Server sẽ báo lỗi rõ ràng nếu thiếu một trong hai cấu hình này.

### 2. Tạo database, chạy migration và seed

Ứng dụng tự chạy migration (`MigrateAsync`) và seed dữ liệu demo idempotent khi khởi động. Chạy lệnh dưới đây một lần để tạo database từ trống (cũng an toàn khi chạy lại):

```powershell
dotnet ef database update --project backend/LibrarySystem.Api --startup-project backend/LibrarySystem.Api
```

(Cần .NET EF tools: `dotnet tool install --global dotnet-ef --version 8.*` nếu máy chưa có.)

### 3. Chạy back-end (cổng 5080)

```powershell
$env:ASPNETCORE_ENVIRONMENT="Development"
$env:ASPNETCORE_URLS="http://localhost:5080"
dotnet run --project backend/LibrarySystem.Api
```

- API: http://localhost:5080/api/health · Swagger (Development): http://localhost:5080/swagger
- Front-end gọi API tại `VITE_API_BASE` (mặc định `http://localhost:5080/api`).

### 4. Chạy front-end (cổng 5173) — terminal riêng

```powershell
cd frontend
npm install
npm run dev
```

`strictPort: true` — nếu cổng 5173 bận, Vite báo lỗi rõ ràng thay vì âm thầm chuyển cổng; hãy đóng tiến trình cũ rồi chạy lại. Mở http://localhost:5173.

### 5. Kiểm thử tự động & build production (tùy chọn)

```powershell
dotnet test backend/LibrarySystem.Api.Tests/LibrarySystem.Api.Tests.csproj
cd frontend; npm run build
```

## Tài khoản demo (chỉ dùng học tập, mật khẩu `123456` cho mọi tài khoản seed)

| Vai trò | Username | Tên | Ghi chú |
|---|---|---|---|
| Sinh viên | `1871020223` | Trần Đại Hiệp (CNTT18-10) | Seed bị chặn mượn: có sách quá hạn + phạt 10.000đ chưa đóng |
| Sinh viên sạch | `1871020022` | Bùi Hữu Tuấn | Không có phiếu/phạt — dùng để thử luồng mượn/đặt trước |
| Thủ thư | `thuthu` | Phạm Thu Hằng | Duyệt phép mượn, xử lý trả, thu phạt, nhập sách, báo cáo |
| Quản trị | `admin` | Quản trị thư viện | Toàn quyền thủ thư + miễn phạt (waive), sửa LoanRule, xóa đầu sách |

Seed còn có khoảng 30 bạn đọc mẫu (mã `1871020001`…), một tài khoản demo đã khóa thẻ `1871020999` (không đăng nhập được), 61 đầu sách / 212 bản sao / 8 danh mục. Mật khẩu tạm khi tạo mới/đặt lại mật khẩu bạn đọc chỉ hiển thị 1 lần (luồng demo học tập).

## Quy tắc mượn hiện hành (LoanRule trong DB)

Tối đa 5 cuốn · hạn mượn 14 ngày · gia hạn 1 lần +7 ngày · lấy sách trong 48 giờ sau duyệt · phạt 5.000đ/ngày/cuốn quá hạn (theo ngày lịch Việt Nam; trả trong ngày hạn trả = 0 ngày) · chặn đăng ký mới khi có sách quá hạn hoặc phạt chưa đóng. Miễn phạt chỉ Admin kèm lý do. Admin sửa các ngưỡng này tại `/staff/settings`; thay đổi chỉ áp dụng cho nghiệp vụ mới, phiếu và phạt cũ giữ nguyên hạn/đơn giá đã lưu.

## Chức năng chính

- **Catalog & chi tiết sách** (`/catalog`, `/books/:id`): tìm theo tên/tác giả/ISBN, lọc danh mục/ngôn ngữ/tình trạng, sắp xếp; panel kiểm tra điều kiện mượn và đặt trước rõ ràng theo từng mục đạt/không đạt.
- **Mượn/trả/phạt**: đăng ký → kiểm tra điều kiện bằng LoanRule → thủ thư duyệt (gán bản sao cụ thể → Reserved) hoặc từ chối kèm lý do → xác nhận lấy sách (hạn trả +14 ngày) → gia hạn/hủy → trả theo mã phiếu hoặc mã bản sao kèm tính phạt quá hạn theo ngày lịch VN → ghi nhận đóng phạt tại quầy, Admin miễn phạt. Mọi chuyển trạng thái chạy trong transaction, có thông báo + nhật ký kiểm toán; trả lại phiếu đã trả bị từ chối (không tạo phạt trùng).
- **Đặt trước FIFO** (`/my-reservations`, `/staff/reservations`): chỉ cho sách hết; bản sao trả về ưu tiên người đầu hàng; có gia hạn lấy sách tự động (lazy expiration khi gọi API liên quan).
- **Quản lý bạn đọc** (`/staff/readers`): tạo/sửa/khóa/mở khóa/đặt lại mật khẩu bạn đọc (Librarian chỉ quản lý Student; Admin tạo được cả Librarian/Admin).
- **Nhập Excel/CSV** (`/staff/import`): tải mẫu `.xlsx`, xem trước từng dòng (hợp lệ/lỗi theo trường), 3 chế độ `CreateOnly` (mặc định an toàn) / `UpdateByIsbn` / `AddCopies`, tùy chọn tạo danh mục mới. Dòng hợp lệ được nhập, dòng lỗi bị bỏ qua và báo cáo; không lưu file tải lên trên máy chủ.
- **Báo cáo & xuất file** (`/staff/reports`): mượn theo tháng, quá hạn hiện tại, phạt theo tháng/trạng thái/loại khoản, tồn kho theo danh mục, sách mượn nhiều, bạn đọc tích cực, đặt trước. Xuất CSV/Excel tôn trọng bộ lọc; chỉ Librarian/Admin.
- **Mất/hư sách**: khi trả chọn Trả bình thường / Sách hư hỏng / Mất sách; bồi thường do thủ thư nhập hoặc lấy `Book.ReplacementPrice`. Khoản bồi thường lưu riêng (`ChargeType=LostBook/DamagedBook`, DailyRate=0) tách bạch với phạt quá hạn. Đánh dấu tìm thấy (`CopyFound`) đưa bản sao về Available, không xóa lịch sử bồi thường (chỉ Admin miễn được). Bản sao Lost/Damaged không bao giờ được gán cho đặt trước.
- **Nhật ký kiểm toán** (`/staff/audit-logs`): lọc người thực hiện/hành động/đối tượng/từ khóa/khoảng ngày, phân trang, xuất CSV/Excel; không chứa mật khẩu/token.
- **Dữ liệu demo**: tại `/staff/settings` (Admin, Development): `CLEAN_SMOKE_DATA` chỉ xóa bản ghi kiểm thử đã đánh dấu rõ; `RESET_DEMO_DATA` xóa toàn bộ nghiệp vụ rồi seed lại bộ demo gốc.

## Cấu trúc repo

```
frontend/                       Vue app (views theo tính năng; router lazy-load theo màn hình)
backend/LibrarySystem.Api/      API (Controllers theo resource, Services nghiệp vụ, DTOs, Data/Seed, Migrations)
backend/LibrarySystem.Api.Tests/ xUnit tests (EF InMemory, không cần SQL Server)
docs/                           architecture.md, database.md, api.md, screenshots/final/ (ảnh chụp cuối 1440×900 & 390×844)
```

## Tài liệu

- `docs/architecture.md` — kiến trúc, state machine, quy tắc nghiệp vụ.
- `docs/database.md` — thực thể, quan hệ, migrations, seed.
- `docs/api.md` — danh sách endpoint, phân quyền, mã lỗi.
- `docs/screenshots/final/` — 16 ảnh chụp màn hình cuối (14 desktop 1440×900 + 2 mobile 390×844).

## Giới hạn đã biết

- Chưa thanh toán phạt/bồi thường trực tuyến — ghi nhận đóng/miễn tại quầy (đúng phạm vi đồ án).
- Hết hạn tự động (cửa sổ lấy sách, lượt đặt trước Ready) chạy lazy ở đầu các API liên quan, chưa có background job.
- Import theo ngữ nghĩa bỏ qua dòng lỗi (dòng hợp lệ vẫn nhập), không rollback toàn file — đã ghi rõ trong UI.
- Giá thay thế của sách seed để trống: khi báo mất/hư, thủ thư nhập tiền bồi thường trực tiếp tại màn hình trả.
- Chunk chính của Vite (Vuetify) vẫn >500kB dù đã lazy-load theo route — cảnh báo build, không chặn tính năng.
