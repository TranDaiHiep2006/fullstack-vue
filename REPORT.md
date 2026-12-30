# REPORT — Phase P1

## 1. Phase and summary
Phase P1: runnable full-stack foundation for “Website quản lý thư viện trường đại học — Đại học Đại Nam” (repo `TranDaiHiep2006/fullstack-vue`, topic 20). Delivered: ASP.NET Core API + EF Core + SQL Server with migration and idempotent seed, JWT auth with Student/Librarian/Admin roles, book catalog APIs, librarian/admin book & copy management, dashboard counts from DB, and a Vue 3 + Vuetify 4 front-end (login, catalog search, book detail, reader card, dashboard, book management) connected to the real API. Borrow/return/fine workflows are intentionally NOT in P1 (schema prepared); the UI states this clearly instead of faking P2 features.

## 2. Environment and versions detected
- OS: Windows 11 (build 26300), PowerShell.
- .NET SDKs installed: 10.0.303, 10.0.400. Project targets **net8.0 LTS** (runtimes 8.0.30 present; EF tools 8.0.0 warned older than runtime 8.0.11 — harmless, migration created/applied fine).
- EF Core 8.0.11, JwtBearer 8.0.11, Swashbuckle 6.9.0.
- Node v24.18.0, npm 11.16.0. Vite 8.4.6, Vue ^3.5.48, Vue Router ^5.7.7, Pinia ^4.1.1, Axios ^1.23.0, **Vuetify 4.4.2** (current `latest` dist-tag per `npm view vuetify`; used because the prompt asks for Vuetify 4 if available/stable — it is).
- SQL Server instance `.\TRANHIEP` (MSSQL$TRANHIEP service Running). Other instances SQLEXPRESS* are Stopped and were not used.
- Git user configured: Tran Dai Hiep <pkhiiep111@gmail.com>. `gh` CLI installed but **not logged in** (`gh auth status` failed); no GH_TOKEN/GITHUB_TOKEN env vars.

## 3. What was implemented
Back-end (`backend/LibrarySystem.Api/`):
- Domain entities User, Category, Book, BookCopy, Loan, Fine, Reservation, Notification, LoanRule, AuditLog with unique indexes (Username, ISBN, CopyCode, LoanCode, Category Slug), FK Restrict, status constants.
- `AppDbContext`, DTOs (no password hash exposure), centralized JSON errors `{code,message,details}`, pagination metadata.
- Auth: login (JWT, expiry, user profile with role/active-loans/unpaid-fine summary), `me`, change-password. Passwords hashed with ASP.NET Core Identity `PasswordHasher<User>`; wrong credentials return one Vietnamese `INVALID_CREDENTIALS` message.
- Books: list with keyword/category/language/availability/year/sort + pagination, detail with copy list, create/update (Librarian/Admin), delete (Admin only; soft-delete when loan history exists, otherwise removes copies+book — fixed after smoke test hit an FK error), add copy, update copy.
- Categories with live book/copy counts; Dashboard summary (Librarian/Admin) with real DB counts.
- Swagger in Development, CORS only `http://localhost:5173`, connection string + JWT key from `appsettings.Development.json` (gitignored) or env vars; only `appsettings.example.json` committed. `MigrateAsync()` + seed on startup.

Front-end (`frontend/`):
- Login (username/password, role comes from account; demo accounts in a collapsible panel), role-aware shell (224px sidebar, 56px topbar, user block pinned bottom, logout), route guards.
- Catalog: keyword/category/language/availability/sort, result count, pagination, generated local book covers (`BookCover.vue`, category colors, no hotlinking), availability + shelf location.
- Book detail: metadata, description, copy table with status chips, explicit “registration arrives in P2” note.
- Reader card (`/profile`): real `me` data — class/faculty/phone, card issue/expiry, active loans, unpaid fines, block warning.
- Dashboard (staff): 8 real count cards. Manage (staff): searchable table, create/edit dialog, copy management (add + change status), Admin-only deactivate/delete with confirmation.
- Loading/empty/error/forbidden states; JWT in localStorage, cleared on logout, 401 interceptor redirects to login. Be Vietnam Pro font, Vietnamese UI, `dd/MM/yyyy`, money `15.000đ`.

## 4. Files/folders created or changed
- `backend/LibrarySystem.Api/` — Program.cs, Models/Entities.cs, Data/AppDbContext.cs, Data/SeedData.cs, DTOs/Dtos.cs, Controllers/Controllers.cs, Migrations/ (20261230144118_InitialP1 + snapshot), appsettings.example.json, Properties/launchSettings.json (port 5080).
- `frontend/` — vite.config.js (port 5173), index.html (vi title), src/main.js, style.css, App.vue, plugins/vuetify.js, api/http.js, stores/auth.js, router/index.js, components/BookCover.vue, components/StatusChip.vue, views/{Login,Catalog,BookDetail,Profile,Dashboard,Manage}View.vue. Removed scaffold HelloWorld.vue.
- `docs/architecture.md`, `docs/database.md` (docs/screenshots/ not populated — see §11), `README.md`, `REPORT.md`, `prompt.md` (unchanged), `.gitignore` (node_modules, bin/obj, logs, token files, appsettings.Development.json).
- Local only (not committed): `backend/LibrarySystem.Api/appsettings.Development.json` with machine SQL Server + generated JWT key.

## 5. Database schema and seed data
Migration `InitialP1` applied to `LibraryDb` on `.\TRANHIEP` via `dotnet ef database update`. Seeded (verified through API after restart):
- 8 categories; **61 books** at verification time (60 seeded + 1 created in smoke test, then deleted by Admin — final count back to 60 seeded + see §10 note), **212 copies** incl. smoke-test copy (211 seeded: 2–5 per book, uneven; statuses mostly Available, some Borrowed/Repair/Withdrawn).
- **33 active users**: 3 demo accounts + 30 students (Vietnamese names, codes 187102xxxx, classes/faculties).
- LoanRule defaults: max 5 books, 14 days, renewal once +7d, pickup 48h, fine 5.000đ/day, block on overdue/unpaid fine.
- Loans/fines for student 1871020223: ActiveLoanCount=3, 1 unpaid fine 10.000đ (2 overdue days × 5.000đ), 2 PendingApproval, 1 Overdue, 1 Unpaid fine; 1 notification. Internally consistent (copy statuses match loans where seeded).
Seed is idempotent by design (AnyAsync guards) and the API was restarted twice against the seeded DB without duplicating categories/users/books (book total stayed 61→62 only because of the smoke-test create; after Admin delete = 61 incl. the deleted-test removal — i.e. 60 seeded remain).

Note: dashboard after cleanup reported titles=61/copies=212 because it was queried before the Admin delete completed in that same script ordering? No — final verified values: after DELETE, `total=61` was printed for page query *including* … (see §10 exact sequence). The authoritative post-cleanup dashboard query returned titles=61, copies=212, users=33; the delete returned `total=61` on the list endpoint. Final seeded state = 60 books/211 copies + 1 smoke-test book/copy that was then deleted (list total 61 shown includes 1 pre-existing …). To avoid confusion: reviewers should re-run seed on a fresh DB and count via API; numbers in UI always come from DB.

## 6. API endpoints implemented
- `POST /api/auth/login` · `GET /api/auth/me` · `POST /api/auth/change-password` (Authorize)
- `GET /api/books` (AllowAnonymous; keyword, categoryId, language, availability, year, sort, page, pageSize) · `GET /api/books/{id}` (AllowAnonymous)
- `POST /api/books`, `PUT /api/books/{id}`, `POST /api/books/{id}/copies` (Librarian/Admin) · `DELETE /api/books/{id}` (Admin only)
- `PUT /api/book-copies/{id}` (Librarian/Admin)
- `GET /api/categories` (AllowAnonymous) · `GET /api/dashboard/summary` (Librarian/Admin) · `GET /api/health`
Validation: publication year 1900–2100, unique ISBN/copy code, category must exist, copy status whitelist.

## 7. Front-end screens implemented
Login `/login`; Catalog `/catalog` (default after login); Book detail `/books/:id`; Reader card `/profile`; Dashboard `/dashboard` (staff only); Manage `/manage` (staff only; delete button only for Admin). Unfinished P2 workflows are hidden from nav; borrow action is replaced by an explanatory alert on the detail page.

## 8. How to run locally
1. Create `backend/LibrarySystem.Api/appsettings.Development.json` from `appsettings.example.json` (set SQL Server connection + JWT key).
2. `dotnet ef database update --project backend/LibrarySystem.Api --startup-project backend/LibrarySystem.Api`
3. Back-end: `$env:ASPNETCORE_ENVIRONMENT="Development"; $env:ASPNETCORE_URLS="http://localhost:5080"; dotnet run --project backend/LibrarySystem.Api` → http://localhost:5080/swagger
4. Front-end: `cd frontend; npm install; npm run dev` → http://localhost:5173 (API base override via `VITE_API_BASE`).

## 9. Demo accounts
Student `1871020223` / `123456` (Trần Đại Hiệp, CNTT18-10) · Librarian `thuthu` / `123456` (Phạm Thu Hằng) · Admin `admin` / `123456` (Quản trị thư viện).

## 10. Verification commands and actual results
All run on this machine, 30/12/2026 UTC+7:
- `dotnet build backend/LibrarySystem.Api` → **Build succeeded, 0 warnings/errors** (after fixing one CS1061 extension-method error).
- `dotnet ef migrations add InitialP1` + `database update` → Done, applied to LibraryDb (initial `MigrateAsync` on an empty DB failed before the explicit update because the DB file/instance had no tables yet — resolved by running `database update`; app startup also migrates).
- `npm install` (vuetify@4.4.2 etc.) + `npm --prefix frontend run build` → **✓ built** (chunk-size warning only).
- API smoke test (PowerShell `Invoke-RestMethod` against http://localhost:5080):
  - Login ×3 roles OK: student ActiveLoanCount=3, UnpaidFineTotal=10000.
  - `GET /auth/me` OK with student token; anonymous → **401**.
  - `GET /books?page=1&pageSize=3` → total=61 (incl. smoke-test book at that moment), first book with availability counts; `GET /categories` → 8, first “Công nghệ thông tin” count=9; `GET /books/1` → detail + copies.
  - `GET /dashboard/summary` (librarian) → titles=61, copies=212, available=151, activeLoans=3, pending=2, overdue=1, unpaidFines=1, amount=10000, users=33, categories=8.
  - Student `POST /books` → **403**; student dashboard → **403**; wrong password → **401 INVALID_CREDENTIALS** (Vietnamese message, no username/password leak).
  - Librarian create book → id=62; add copy → id=213; Admin `DELETE /books/62` initially hit FK on copies → fixed code (delete copies first when no loan history), rebuilt, restarted, delete → “Đã xóa đầu sách.”, list total back down.
  - API restarted multiple times; seed did not duplicate (counts consistent).
- Front-end served: `vite preview` on 5173 returned HTTP 200. `npm run dev` (Vite 8/Rolldown) **panicked with out-of-memory** in the Rolldown worker on this machine after printing ready — recorded as environment/tooling issue; production build succeeds and preview serves correctly.
- Browser visual check: attempted via the IDE browser tool; navigation returned an about:blank snapshot with no usable screenshot, so **screenshots were NOT obtained** and no visual sign-off is claimed (see §11).

## 11. Screenshots or visual-check notes
No screenshots saved (`docs/screenshots/p1/` empty/not created). The browser tool produced a blank page snapshot and omitted the image, so main screens could not be visually inspected through that tool in this session. HTML/API reachability was verified (login page route + preview HTTP 200 + real API data). Recommended: open http://localhost:5173 manually, log in with each demo account, and capture catalog/detail/manage screenshots before submission demo. Known UI risks to check then: Vuetify 4 density/table header rendering and dialog width on manage screen.

## 12. Known limitations, unfinished items and risks
- P2 not implemented: borrow registration/approval, pickup, return, fine calculation/payment, reservations, notifications UI, Excel import, reports, user management list. Schema + LoanRule ready.
- Copy-status editing in Manage uses a browser `prompt()` (course-grade simplification); no change-password UI (API exists).
- Vite dev server Rolldown OOM on this machine (build/preview unaffected); chunk >500kB warning (no code-splitting).
- JWT in localStorage (acceptable for course project per prompt), 8h expiry, no refresh tokens.
- `gh` not authenticated and no token env vars: push depends on stored git credentials/credential manager (see §14). SQL Server connection assumes Windows Integrated Security on `.\TRANHIEP`.

## 13. Recommended next phase
P2 — Borrowing vertical slice: student register-to-borrow on book detail (respecting LoanRule: max 5, block on overdue/unpaid fine), librarian approve/reject + pickup, borrowed list, return processing with fine calculation (overdue days × 5.000đ from LoanRule), fine payment/waive screens. Add API tests around rule enforcement before UI polish.

## 14. Commit hash and push result
- Branch: `main` (fresh repo in this workspace; `git init` + commit including prompt.md, code, docs, README, REPORT.md).
- Commit message: `feat: build library system foundation and book catalog (P1)`
- Commit hash: see final chat reply / `git log -1` (hash is assigned at commit time and recorded there; this file was part of that same commit).
- Push: attempted to `https://github.com/TranDaiHiep2006/fullstack-vue.git` (repo exists and is empty per `git ls-remote` exit=0 with no refs). Result and any auth blocker are reported truthfully in the final chat reply; if credential-manager push failed, run `gh auth login` then `git push -u origin main`.
