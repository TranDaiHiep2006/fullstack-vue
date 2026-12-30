# P1 — Full-stack University Library Management System

You are the implementation agent for this repository. Read this entire file before writing code. Complete Phase P1 only, verify it by actually running the applications, write `REPORT.md`, commit everything, and push to GitHub.

Do not ask questions unless a real blocker makes implementation impossible. For minor choices, use the defaults in this prompt and record the decision in `REPORT.md`.

## 1. Project context

- Repository: `TranDaiHiep2006/fullstack-vue`
- Course project: personal full-stack project, topic 20.
- Product: Website quản lý thư viện trường đại học — Đại học Đại Nam.
- Mandatory lecturer-required functions for the complete project:
  1. Search and browse books.
  2. Register to borrow books.
  3. Borrow/return processing.
  4. Calculate overdue fines.
- Additional useful functions will be added gradually in later phases. Do not try to build every possible feature in P1.
- Roles: `Student`, `Librarian`, `Admin`.
- The Stitch screens supplied by the owner are only a rough layout reference. Do not copy them literally. The owner considers them not beautiful enough and too AI-looking.

## 2. P1 objective

Build a runnable full-stack foundation with a real database, real authentication/authorization, seeded demo data, a polished application shell, and a complete vertical slice for book discovery.

P1 must deliver:

1. Repository structure for front-end, back-end, documentation, prompt and report.
2. ASP.NET Core Web API with Entity Framework Core and SQL Server.
3. Database schema for the core library domain, including entities needed by later borrowing/fine phases.
4. JWT authentication and role-based authorization for Student, Librarian and Admin.
5. Seeded demo accounts, categories, books, physical copies and enough related data for a convincing demo.
6. Book catalog APIs: search, filter, sort, pagination, detail and availability.
7. Librarian/Admin book-management APIs: create, update, soft-delete/deactivate, manage physical copies.
8. Vue front-end with login, role-aware shell/navigation, book search, book detail, reader profile/card placeholder backed by real current-user data, and librarian book management.
9. README with exact setup/run instructions and demo accounts.
10. Verification evidence in `REPORT.md`: commands run, results, URLs/ports, screenshots if available, known limitations and next-phase recommendations.

P1 does not need to complete borrow approval, return processing, fine payment, reservations, notifications, Excel import or reports. Prepare the data model for them, but do not create fake screens that pretend those workflows already work. Navigation items for later phases may exist only if they lead to a clearly marked “Đang phát triển ở phase sau” state; preferably hide unfinished workflows from the main navigation until implemented.

## 3. Technology defaults

### Front-end

- Vue 3 with Composition API and `<script setup>`.
- Vite.
- Vue Router.
- Pinia.
- Axios.
- Vuetify. Use the latest stable version compatible with the installed Vue/Vite versions. The course material refers to Vuetify 4; use Vuetify 4 if it is available and stable in the environment, otherwise use the latest stable compatible Vuetify release and explain why in `REPORT.md`.
- Material Design Icons.
- No TypeScript unless the existing environment already requires it. Prefer JavaScript for course readability.

### Back-end

- ASP.NET Core Web API using the installed .NET SDK. Prefer the latest LTS available on the machine.
- Entity Framework Core with SQL Server provider.
- JWT bearer authentication.
- Secure password hashing. Use ASP.NET Core Identity password hashing or BCrypt; never store plain-text passwords.
- Swagger/OpenAPI enabled in Development.
- CORS configured only for the local front-end origin.
- Validation with data annotations or FluentValidation. Keep the approach consistent.
- Centralized error responses with a predictable JSON shape.

### Database

- SQL Server local instance by default.
- Connection string must come from environment variable, user secrets or `appsettings.Development.json` that is ignored by Git if it contains machine-specific values.
- Commit only a safe example configuration such as `appsettings.example.json` or documented environment variables. Never commit real passwords, JWT secrets or personal credentials.
- Provide EF Core migrations. The application should be able to create/update the database from migrations and seed demo data idempotently.

## 4. Repository structure

Create a clean structure similar to:

- `frontend/` — Vue application.
- `backend/` — ASP.NET Core solution/project.
- `docs/` — architecture, database and API notes.
- `prompt.md` — this current phase prompt.
- `REPORT.md` — agent report for the current phase.
- `README.md` — setup, run, demo accounts, project overview.
- `.gitignore` — appropriate for Node, .NET, IDE files, local settings, build output and secrets.

Do not commit `node_modules`, `bin`, `obj`, local database files, `.env` files with secrets, or machine-specific absolute paths.

## 5. Domain model

Design the schema carefully now so later phases do not require a rewrite. At minimum include:

- `User`: id, username/student code, full name, email, password hash, role, class code, faculty, phone, avatar/initials if needed, card issue/expiry dates, status, created/updated timestamps.
- `Category`: id, name, slug/code, description, display order, active flag.
- `Book`: id, title, author, ISBN, category, publisher, publication year, language, page count, description, cover image path or generated-cover metadata, shelf location, status, created/updated timestamps.
- `BookCopy`: id, book id, copy/barcode code, shelf location, condition, status such as Available, Borrowed, Reserved, Repair, Lost, Damaged, Withdrawn.
- `Loan`: id, loan code, student id, book copy id, registration date, approved date/by, pickup deadline, borrow date, due date, return date, renewal count, status such as PendingApproval, ApprovedWaitingPickup, Borrowed, Returned, Overdue, Cancelled, Rejected, Lost.
- `Fine`: id, loan id, student id, overdue days, daily rate, amount, reason, status such as Unpaid, Paid, Waived, created date, paid date, payment method, collected by, note.
- `Reservation`: id, student id, book id, created date, expiry date, queue position/status.
- `Notification`: id, user id, type, title, message, related entity, read flag, created date.
- `LoanRule`: singleton/settings entity for max books, loan days, renewal days, max renewals, pickup window hours, daily fine, block-on-overdue and block-on-unpaid-fine flags.
- `AuditLog`: id, actor user id, action, entity type/id, summary, created date.

Use enums or constrained string values consistently. Add unique indexes for username/student code, ISBN where appropriate, book-copy code and loan code. Add indexes for common searches and foreign keys. Use soft delete/deactivation for books and users where deletion would break history.

Default loan rules:

- Maximum simultaneous borrowed/approved books: 5.
- Loan period: 14 days.
- Renewal: once, +7 days.
- Pickup window after approval: 48 hours.
- Overdue fine: 5,000 VND per book per day.
- Block new registration when the student has an overdue book or unpaid fine.

These rules must be stored in the database/settings, not scattered as magic numbers.

## 6. Seed data

Seed idempotently. Running the back-end twice must not duplicate data.

Demo accounts, clearly documented as demo-only:

- Student: username `1871020223`, password `123456`, name `Trần Đại Hiệp`, class `CNTT18-10`.
- Librarian: username `thuthu`, password `123456`, name `Phạm Thu Hằng`.
- Admin: username `admin`, password `123456`, name `Quản trị thư viện`.

Seed at least:

- 8 categories: Công nghệ thông tin, Kinh tế, Ngoại ngữ, Luật, Y học, Toán – Cơ bản, Lý luận chính trị, Văn học.
- 60 realistic Vietnamese university textbook titles with authors, publishers, years, ISBN-like codes, descriptions, language, page counts and shelf locations.
- About 180 physical copies distributed unevenly across books, with statuses mostly Available and some Borrowed/Repair/Withdrawn.
- At least 30 student users with Vietnamese names, student codes, classes and faculties.
- A small set of loans and fines in different states so later phases and dashboard counts have realistic data. If loan/fine APIs are not implemented in P1, seeded records must still be internally consistent.
- Loan rules using the defaults above.

Data must be internally consistent. Do not invent huge totals that contradict the seeded records. Counts shown in the UI must come from the API/database, not hard-coded marketing numbers.

Book covers: do not hotlink random copyrighted cover images. Generate tasteful local cover placeholders from title/author/category colors, or create local SVG/CSS cover components. Covers must look deliberate and readable at card size; tiny unreadable text inside miniature covers is not acceptable.

## 7. Back-end API for P1

Implement and document at least:

### Authentication

- `POST /api/auth/login`
- `GET /api/auth/me`
- Optional `POST /api/auth/change-password` if it fits cleanly.

Login response must include JWT, expiry and current user profile with role. Invalid credentials return a clear Vietnamese-friendly error code/message without revealing whether username or password was wrong.

### Books

- `GET /api/books` with query parameters for keyword, category, language, availability, publication year, sort and pagination.
- `GET /api/books/{id}` with bibliographic details, total copies, available copies and copy list.
- `GET /api/categories` with book counts.
- `POST /api/books` — Librarian/Admin only.
- `PUT /api/books/{id}` — Librarian/Admin only.
- `DELETE /api/books/{id}` — Admin only or Librarian/Admin according to a documented rule; implement as soft delete/deactivation if copies/history exist.
- `POST /api/books/{id}/copies` — Librarian/Admin only.
- `PUT /api/book-copies/{id}` — Librarian/Admin only for condition/status/location.
- `GET /api/dashboard/summary` — Librarian/Admin only, returning real counts from the database: titles, copies, available copies, active loans, pending approvals, overdue loans, unpaid fines.

Use DTOs; do not expose password hashes or internal fields. Return pagination metadata. Validate ISBN uniqueness, required fields, year range, copy-code uniqueness and invalid status transitions where applicable.

Authorization must be enforced on the server. Hiding buttons in Vue is not sufficient.

## 8. Front-end for P1

Implement these screens with real API data:

1. Login screen with Student/Librarian/Admin handled by the account role after login. Do not force users to guess a role tab if the account already determines the role; a simple username/password form is preferred. Show demo accounts in a discreet collapsible/help area for course demo.
2. Role-aware application shell: sidebar, top bar, current user, logout, active navigation state, notification icon only if backed by real data or clearly non-functional placeholder removed.
3. Student book search: keyword search, category/language/availability filters without duplicated controls, sorting, result count, pagination, dense book rows/cards, availability and shelf location.
4. Book detail: cover, metadata, description, availability, copy table, eligibility summary if current-user loan/fine data is available. The borrow-registration action may be disabled with a clear note that it arrives in P2, or omitted until P2. Do not fake a successful registration.
5. Reader profile/card: current user information, card status, class/faculty, issue/expiry dates and basic account summary from API data.
6. Librarian/Admin dashboard summary using real API counts, with useful lists only if backed by real seeded/API data.
7. Librarian/Admin book management: searchable/filterable/paginated table, add/edit book drawer or dialog, deactivate/delete confirmation, copy management for a selected book. The drawer must not cut off table columns in a broken way.
8. Admin-only user/reader list if it fits P1 cleanly; otherwise document it as P2 and do not fake it.

Handle loading, empty, error, unauthorized and session-expired states. Persist JWT safely for a course project and clear it on logout. Route guards must redirect unauthenticated users to login and block wrong-role routes.

## 9. Visual design direction

The owner wants a beautiful interface, but not generic AI-looking. Design it as a real Vietnamese university library operations system.

Requirements:

- Mostly white and neutral light-gray surfaces. Use deep library green only as an accent for logo, active navigation, primary actions and selected states.
- Do not use warm beige everywhere. Do not repeat dark green on every chip, chart, badge and secondary button.
- Border radius 6–8px, 1px neutral borders, minimal shadow. No glassmorphism, gradients, glow, decorative blobs, emoji or marketing hero sections.
- Dense but readable layout. Tables should fill available height with sticky headers and pagination at the bottom. Avoid screens ending halfway down with a large blank area.
- Sidebar about 216–232px, compact navigation, user block pinned at bottom. Top bar about 56px.
- Typography: Be Vietnam Pro or Inter with full Vietnamese support. Page title about 22px semibold, section title 15px, body/table 14px, metadata 12–13px. ISBN, student codes and copy codes in a mono font.
- Status colors are semantic only: green available/approved/paid, amber waiting/due soon, red overdue/rejected/unpaid, gray closed/cancelled/withdrawn.
- Book covers are generated local designs with readable title/author at detail size and clean thumbnails in lists.
- Responsive behavior: sidebar collapses on narrow screens; tables scroll horizontally without breaking; forms remain usable on tablet/mobile widths.
- All visible UI text in Vietnamese, except standard terms such as ISBN. Dates `dd/MM/yyyy`, money `15.000đ`.

Before finishing, visually inspect the main screens. Fix obvious spacing, alignment, overflow, contrast and empty-space problems. If screenshot tooling is available, save screenshots under `docs/screenshots/p1/` and reference them in `REPORT.md`. Do not commit screenshots containing secrets.

## 10. Documentation

Update `README.md` with:

- Project purpose and mandatory functions.
- Technology stack.
- Repository structure.
- Prerequisites and versions actually used.
- Database setup and connection-string configuration without real secrets.
- Exact back-end run commands and URL.
- Exact front-end run commands and URL.
- Demo accounts.
- Seed/reset instructions.
- Current phase status and what is not implemented yet.

Add `docs/architecture.md` and `docs/database.md` summarizing layers, entities, relationships, roles, loan rules and API endpoints. Keep documentation truthful; do not claim unfinished features are complete.

## 11. Verification requirements

Actually run the project. At minimum:

- Restore/build back-end successfully.
- Apply migrations to a real SQL Server database available in the environment, or clearly report the exact blocker if SQL Server is unavailable.
- Start back-end and smoke-test login, current user, book search, book detail, categories, dashboard summary and one authorized write operation.
- Verify unauthorized access is rejected and a Student cannot call Librarian/Admin write APIs.
- Install front-end dependencies, run production build successfully, start dev server and check login/search/detail/management screens against the real API.
- Check browser console for obvious runtime errors if tooling is available.
- Re-run seed/startup once to confirm idempotency or document why it cannot be checked.

Do not report success for anything not actually run. If a check fails, fix it if possible; otherwise record the exact command, error summary and impact in `REPORT.md`.

## 12. Git and report workflow

- Work on branch `main` unless the repository already has a different established default branch.
- Keep `prompt.md` as the single current-phase prompt file. Do not create `prompt-p1.md`, `prompt-p2.md`, etc.
- Write `REPORT.md` with these sections:
  1. Phase and summary.
  2. Environment and versions detected.
  3. What was implemented.
  4. Files/folders created or changed.
  5. Database schema and seed data.
  6. API endpoints implemented.
  7. Front-end screens implemented.
  8. How to run locally.
  9. Demo accounts.
  10. Verification commands and actual results.
  11. Screenshots or visual-check notes.
  12. Known limitations, unfinished items and risks.
  13. Recommended next phase.
  14. Commit hash and push result.
- Commit code, documentation, `prompt.md` and `REPORT.md` together in one clear commit for P1, for example `feat: build library system foundation and book catalog (P1)`.
- Push to GitHub. Do not amend a pushed commit. Do not force-push.
- In your final chat reply, paste the full `REPORT.md` content and include the commit hash. If the report is too long for one message, paste it in consecutive messages without omitting sections.

## 13. Acceptance criteria for P1

P1 is accepted only if:

- A fresh clone can follow `README.md` to configure SQL Server, run migrations/seed, start API and front-end.
- Student, Librarian and Admin demo accounts can log in and see role-appropriate navigation.
- Book search/filter/pagination/detail use real API/database data.
- Librarian/Admin can create/edit a book and manage copies; Student cannot.
- Dashboard counts match seeded database records.
- Front-end production build and back-end build pass.
- No secrets or build artifacts are committed.
- `REPORT.md` is detailed, truthful and pushed with the code.
