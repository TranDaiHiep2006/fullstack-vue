# Kiến trúc (P1)

## Tổng quan
Monorepo 2 tầng: Vue SPA (`frontend/`, cổng 5173) gọi ASP.NET Core Web API (`backend/LibrarySystem.Api/`, cổng 5080) qua REST/JSON + JWT Bearer; API dùng EF Core 8 + SQL Server. CORS chỉ cho phép origin front-end local.

## Back-end (theo lớp trong một project cho đồ án)
- `Models/Entities.cs` — thực thể + hằng số vai trò/trạng thái.
- `Data/AppDbContext.cs` — DbContext, unique index (Username, ISBN, CopyCode, LoanCode, Category Slug), FK Restrict, index tìm kiếm/trạng thái.
- `Data/SeedData.cs` — seed idempotent: kiểm tra tồn tại trước khi thêm.
- `DTOs/Dtos.cs` — DTO vào/ra (không lộ `PasswordHash`), `PagedResult<T>`, `ErrorResponse{code,message,details}`.
- `Controllers/Controllers.cs` — Auth, Categories, Books, BookCopies, Dashboard. Phân quyền bằng `[Authorize(Roles=...)]` phía server.
- `Program.cs` — DI, Swagger (Development), JWT + handler 401/403 JSON thống nhất, CORS, middleware lỗi tập trung, `MigrateAsync()` + seed khi khởi động.

Luồng lỗi: 401 `UNAUTHORIZED`, 403 `FORBIDDEN`, 400 `VALIDATION_ERROR/DUPLICATE_*`, 404 `NOT_FOUND`, đăng nhập sai `INVALID_CREDENTIALS` (không tiết lộ sai username hay mật khẩu).

## Front-end
- `src/api/http.js` — Axios instance, gắn JWT từ localStorage, 401 → xoá token về `/login`; helper format ngày `dd/MM/yyyy`, tiền `15.000đ`.
- `src/stores/auth.js` — Pinia store: user, `isStaff/isAdmin`, login/refresh/logout.
- `src/router/index.js` — route guard: chưa đăng nhập → `/login`; route staff chặn Student.
- `src/views/` — Login, Catalog, BookDetail, Profile, Dashboard, Manage. `BookCover.vue` sinh bìa local từ màu/tên sách (không hotlink ảnh bản quyền), `StatusChip.vue` map màu trạng thái ngữ nghĩa.
- Shell: sidebar 224px trắng, accent xanh thư viện `#14532d` chỉ cho logo/active/primary; topbar 56px; radius 6–8px, border 1px trung tính, bóng tối thiểu.

## Phân quyền
| Thao tác | Student | Librarian | Admin |
|---|---|---|---|
| Xem/tìm sách, chi tiết, danh mục | ✓ | ✓ | ✓ |
| Xem thẻ bạn đọc của mình | ✓ | ✓ | ✓ |
| `POST/PUT /books`, thêm/sửa bản sao | ✗ (403) | ✓ | ✓ |
| `DELETE /books/{id}` (soft-delete nếu có lịch sử mượn; không có lịch sử thì xoá kèm bản sao) | ✗ | ✗ | ✓ |
| `GET /dashboard/summary` | ✗ (403) | ✓ | ✓ |

## API P1
`POST /api/auth/login`, `GET /api/auth/me`, `POST /api/auth/change-password`, `GET /api/books` (keyword, categoryId, language, availability, year, sort, page, pageSize), `GET /api/books/{id}`, `POST/PUT/DELETE /api/books`, `POST /api/books/{id}/copies`, `PUT /api/book-copies/{id}`, `GET /api/categories`, `GET /api/dashboard/summary`, `GET /api/health`.
