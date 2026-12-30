# P2 — Borrowing, Return and Overdue Fine Workflow

You are the implementation agent for this repository. Read this entire file before writing code. Complete Phase P2, verify it by actually running the applications, update the project context, write `REPORT.md`, commit everything, and push to GitHub.

Do not ask questions unless a real blocker makes implementation impossible. For minor choices, use the defaults in this prompt and record the decision in `REPORT.md`.

## 0. Important repository policy

This is a university assignment. During development, AI workflow files may be committed so later phases keep continuity, but they are temporary support files, not part of the final submission.

Temporary AI workflow files:

- `AGENTS.md`
- `CONTEXT.md`
- `prompt.md`
- `REPORT.md`

Keep them during development. In the final cleanup phase, after the product is complete and verified, these files must be removed from the repository before submission. Do not delete them in P2.

Only commit files that belong in the project or are needed for phase continuity. Never commit secrets, local settings, build output, dependency folders, database files, temporary scripts, raw logs or machine-specific paths.

## 1. Current state from P1

Repository: `TranDaiHiep2006/fullstack-vue`

P1 commit: `14816bf feat: build library system foundation and book catalog (P1)`

Already implemented:

- ASP.NET Core 8 Web API + EF Core 8 + SQL Server.
- Vue 3 + Vite + Vue Router + Pinia + Axios + Vuetify 4.
- JWT authentication and roles: Student, Librarian, Admin.
- Entities: User, Category, Book, BookCopy, Loan, Fine, Reservation, Notification, LoanRule, AuditLog.
- Seed data: categories, about 60 books, about 211 copies, 33 users, sample loans/fines, loan rules.
- Book catalog search/filter/pagination/detail.
- Librarian/Admin book and copy management.
- Dashboard counts from database.
- Demo accounts:
  - Student `1871020223` / `123456`
  - Librarian `thuthu` / `123456`
  - Admin `admin` / `123456`

Known P1 issues to fix in P2:

1. `AGENTS.md` and `CONTEXT.md` do not exist yet.
2. Main screens were not visually inspected and no screenshots were saved.
3. `npm run dev` reportedly panicked with Rolldown out-of-memory on the owner's Windows machine, while production build and preview worked. Diagnose and fix if reasonably possible; do not merely repeat the claim.
4. Much of the code is compressed into very long lines and a few large files. This is hard for a student to read, explain and maintain. Format and split code sensibly without changing behavior unnecessarily.
5. Copy-status editing in Manage uses browser `prompt()`. Replace it with a proper dialog.
6. Error middleware exposes raw exception messages. Do not leak internal exception details to API clients.
7. Swagger is enabled outside Development. Restrict Swagger UI to Development unless there is a documented reason.
8. Unused scaffold assets/readme files should be removed if truly unused.
9. P1 report seed-count explanation was confusing. In P2, report exact counts from a fresh verification query and distinguish seeded data from test-created data. Clean up test data or use clearly named test records and remove them after verification.

## 2. P2 objective

Implement the mandatory borrowing workflow end to end:

1. Student registers to borrow a book.
2. System checks eligibility using `LoanRule` from the database.
3. Librarian/Admin approves or rejects the registration.
4. Librarian/Admin confirms pickup, turning an approved registration into an active loan.
5. Student views current loans, pending registrations, history and fines.
6. Student can cancel a pending registration.
7. Student can renew an eligible active loan once.
8. Librarian/Admin processes return by loan code or copy code.
9. System calculates overdue fine from due date, return date and daily rate in `LoanRule`.
10. Librarian/Admin records fine payment or waives a fine with a reason.
11. Notifications are created for important events and shown in the UI.
12. Dashboard and availability counts stay consistent after every transition.

Reservations/queue, Excel import, advanced reports and user-management expansion are later phases unless a small part is required to make P2 coherent. Do not fake unfinished features.

## 3. First create AGENTS.md and CONTEXT.md

Before feature work, create concise, non-duplicative files.

### `AGENTS.md`

Permanent working rules for future agents. Include:

- Required reading order: `AGENTS.md`, `CONTEXT.md`, `prompt.md`, then only relevant code/docs.
- Product summary and mandatory functions.
- Architecture boundaries: Vue front-end, ASP.NET Core API, EF Core, SQL Server; front-end never accesses database directly.
- Roles and authorization rules.
- Business invariants and loan-rule defaults.
- Coding conventions: readable formatted code, no compressed one-line files, DTOs, server-side validation/authorization, transactions for state transitions, no secrets in Git.
- UI direction: Vietnamese UI, real operations-system look, no generic AI dashboard, no beige/green overload, semantic status colors, dense tables, full-height layouts.
- Verification requirements: build, run, smoke-test APIs, role checks, visual inspection/screenshots, truthful report.
- Git workflow: one phase commit on `main`, update `CONTEXT.md` and `REPORT.md`, push, no amend after push, no force-push.
- Temporary-file policy: `AGENTS.md`, `CONTEXT.md`, `prompt.md`, `REPORT.md` are development support files and must be removed in final cleanup before submission.

### `CONTEXT.md`

Current real project state after P2. Include:

- Implemented features by phase.
- Architecture and versions.
- Database entities and important relationships.
- API endpoints.
- Front-end routes/screens.
- Demo accounts.
- Loan rules and state machine.
- Technical decisions.
- Known limitations and bugs.
- Recommended next phase.
- Exact run commands and ports.

Keep both files concise. Future agents should not need to scan the whole repository to understand the project.

## 4. Business rules and state machine

Use `LoanRule` values from the database. Defaults remain:

- Maximum simultaneous borrowed/approved books: 5.
- Loan period: 14 days.
- Renewal: once, +7 days.
- Pickup window after approval: 48 hours.
- Overdue fine: 5,000 VND per book per day.
- Block new registration when the student has an overdue book or unpaid fine.

Loan states:

- `PendingApproval`: student registered, waiting for librarian decision.
- `ApprovedWaitingPickup`: approved, copy reserved, waiting for pickup before deadline.
- `Borrowed`: student picked up the book; due date is set.
- `Returned`: book returned; fine may exist separately.
- `Rejected`: librarian rejected with reason.
- `Cancelled`: student cancelled before pickup, or system cancelled expired pickup.
- `Overdue` may be stored or derived. Prefer deriving overdue from `Borrowed` + due date in the past for display/counts, unless the existing schema requires stored status. Be consistent and document the choice.
- `Lost` handling may remain for a later phase, but do not break existing enum/status values.

Copy states must stay consistent:

- Registration pending: do not permanently remove a copy from availability unless your design explicitly reserves at registration. Preferred design: check availability at registration; allocate/reserve a specific copy at approval.
- Approved waiting pickup: allocated copy becomes `Reserved`.
- Borrowed: copy becomes `Borrowed`.
- Returned: copy becomes `Available` unless condition is damaged/repair/withdrawn.
- Rejected/cancelled/expired pickup: reserved copy returns to `Available`.

Eligibility checks at registration and again at approval:

- Student account is active.
- Book is active and has at least one available copy, or a copy that can be allocated.
- Student does not already have a pending/approved/active loan for the same book title, unless a documented rule allows it. Default: block duplicate active registration for the same title.
- Count of `PendingApproval` + `ApprovedWaitingPickup` + `Borrowed` loans is below max books.
- No overdue borrowed book.
- No unpaid fine.
- Student card is not expired.

Renewal rules:

- Only `Borrowed` loans can renew.
- Not overdue at renewal time.
- Renewal count below max renewals.
- No unpaid fine and no other overdue book.
- If reservations exist for the title, block renewal. Reservation UI may be later, but the check should exist if data exists.
- New due date = old due date + renewal days.

Fine calculation:

- Overdue days = calendar days between due date and return date, minimum 0. Define clearly whether returning later on the due date is 0 days. Use date-only comparison in Vietnam local time to avoid time-of-day surprises.
- Fine amount = overdue days × daily rate from `LoanRule` at return time. Store daily rate and amount on the `Fine` record so later rule changes do not rewrite history.
- If overdue days = 0, do not create a zero fine unless needed for audit; return response should show fine amount 0.
- If a fine already exists for the loan, do not create duplicates on repeated return calls. Return processing must be idempotent or reject already-returned loans clearly.

Concurrency and transactions:

- Approval, pickup, return, cancellation, renewal and fine payment must run in database transactions.
- Two librarians approving registrations for the last copy must not allocate the same copy twice. Use appropriate transaction isolation, rowversion/concurrency token, or conditional update logic. Document the approach.
- Repeated clicks/retries must not create duplicate loans, fines or notifications.

Audit and notifications:

- Write `AuditLog` for approve, reject, pickup, cancel, renew, return, fine payment and fine waiver.
- Create `Notification` for student on approval, rejection, pickup confirmation, renewal, return with fine, fine payment/waiver and pickup expiry if implemented.
- Notification UI: bell with unread count, dropdown or page, mark one/all as read. Only show real notifications.

Pickup expiry:

- Implement a safe way to expire `ApprovedWaitingPickup` loans past pickup deadline and release copies. This may be a librarian action, a background service, or lazy expiration during relevant API calls. Prefer a simple hosted background service or lazy check with tests. Document the choice. Do not add heavy infrastructure.

## 5. Back-end API for P2

Implement DTOs, validation, authorization and consistent error responses.

Student endpoints:

- `POST /api/loans/register` with book id and optional note/pickup date if supported.
- `GET /api/loans/my` with status filter and pagination.
- `GET /api/loans/my/{id}`.
- `POST /api/loans/my/{id}/cancel`.
- `POST /api/loans/my/{id}/renew`.
- `GET /api/fines/my` with status filter and pagination.
- `GET /api/notifications/my`, `POST /api/notifications/my/{id}/read`, `POST /api/notifications/my/read-all`.
- `GET /api/loans/eligibility` or include eligibility in book detail/current user response. The UI must show why registration is blocked before the student submits.

Librarian/Admin endpoints:

- `GET /api/loans` with filters: status, keyword/student code, book title, date range, overdue only, pagination.
- `GET /api/loans/{id}`.
- `POST /api/loans/{id}/approve`.
- `POST /api/loans/{id}/reject` with required reason.
- `POST /api/loans/{id}/pickup`.
- `POST /api/loans/return` by loan code or copy code, with condition and note.
- `GET /api/fines` with filters: status, student code, date range, pagination.
- `POST /api/fines/{id}/pay` with payment method and note.
- `POST /api/fines/{id}/waive` with required reason. Restrict waiver to Admin if that is the chosen rule; document it.
- Dashboard summary must include pending approvals, approved waiting pickup, active loans, overdue loans, unpaid fine count/amount and returns today if feasible.

Response DTOs must include the fields UI needs without extra calls: loan code, book title/author/cover metadata, copy code, student name/code/class, dates, status, days remaining/overdue, fine amount/status, rejection reason, renewal count and eligibility/block reasons where relevant.

Server must enforce role and ownership:

- Student can only see/cancel/renew own loans and fines.
- Librarian/Admin can process loans/fines.
- Student cannot approve, pickup, return, pay/waive fines through staff endpoints.
- Invalid state transitions return clear Vietnamese error messages with stable error codes.

## 6. Front-end for P2

Add or complete these screens with real API data:

Student:

1. Book detail: eligibility checklist, register-to-borrow button/dialog, disabled state with exact block reason, success feedback and link to my loans.
2. My loans (`/my-loans`): tabs or filters for pending, waiting pickup, borrowed, overdue, returned/history, rejected/cancelled. Show due date, days remaining/overdue, renewal and cancel actions only when eligible.
3. My fines (`/my-fines`): fine table/receipt detail, calculation breakdown, payment status, total unpaid. Payment itself is recorded by librarian; student screen must not fake online payment.
4. Notifications: bell unread count, list, mark read/all read.
5. Reader card/profile: update active loan count, pending count, unpaid fine total and block status from real data.

Librarian/Admin:

6. Borrow approval queue (`/staff/loans/pending` or equivalent): pending registrations, eligibility indicators, approve/reject dialog with reason, approved-waiting-pickup list with pickup confirmation.
7. Loan management (`/staff/loans`): search/filter all loans, detail drawer/dialog, status timeline if feasible.
8. Return processing (`/staff/returns`): enter/scan loan code or copy code, preview loan/book/student, condition selection, fine calculation receipt before confirmation, confirm return, success summary.
9. Fine management (`/staff/fines`): filters, totals, collect payment dialog, waive dialog with reason if permitted.
10. Dashboard: real counts and actionable lists for pending approvals, waiting pickup, overdue loans and unpaid fines. Do not use decorative fake charts.

UI quality requirements:

- Keep the P1 visual direction but polish it after visual inspection.
- Tables dense and readable, sticky headers where useful, pagination/filter bars aligned, empty/loading/error states.
- Status chips semantic and consistent in Vietnamese.
- Dialogs for reject, cancel, renew, return confirmation, payment and waiver. No browser `prompt()` or `alert()` for core workflows.
- Forms validate before submit and show server errors clearly.
- Responsive layout must not break on narrow screens; sidebar behavior must be usable.
- All visible UI text in Vietnamese. Dates `dd/MM/yyyy`, money `15.000đ`.

## 7. Code quality fixes

- Format C# and Vue/JavaScript code readably. Split oversized files by responsibility: controllers by resource, DTOs by area, services for loan/fine business logic, front-end API modules/stores/components/views by feature.
- Do not rewrite the whole project unnecessarily. Refactor only where it improves readability and phase implementation.
- Remove unused scaffold assets and default Vite readme content if unused. Replace `frontend/README.md` with project-specific notes or remove it if root README covers it.
- Replace browser `prompt()` copy editing with a dialog.
- Do not expose raw exception messages in API errors. Log server-side if logging exists; return stable error code and safe Vietnamese message.
- Restrict Swagger UI to Development.
- Keep JSON naming consistent. If changing PascalCase to camelCase, update front-end and docs together and test thoroughly; otherwise document the existing convention in `CONTEXT.md`.

## 8. Tests and verification

Actually run the project. At minimum:

- Back-end build succeeds.
- Front-end production build succeeds.
- Diagnose `npm run dev`. If it still fails, capture exact error, try reasonable fixes such as clean reinstall, Vite config review, Node version check and dependency update/downgrade only if justified. Report the result truthfully.
- Apply migrations if schema changes. Seed remains idempotent.
- API smoke tests with real HTTP calls:
  - Student with unpaid fine/overdue seed data is blocked with correct reason.
  - Eligible student registers for an available book.
  - Duplicate registration for same title is blocked.
  - Librarian approves and a copy becomes Reserved.
  - Librarian confirms pickup and copy becomes Borrowed with due date +14 days.
  - Student renews eligible loan once; second renewal is blocked.
  - Return on time creates no fine and copy becomes Available.
  - Return overdue creates correct fine, for example 3 days × 5.000đ = 15.000đ.
  - Repeated return does not duplicate fine.
  - Librarian records fine payment; student fine list updates.
  - Reject/cancel releases reserved copy where applicable.
  - Student cannot call staff endpoints; student cannot access another student's loan/fine.
- Add automated tests for core loan/fine rules if feasible. Prefer a small back-end test project covering eligibility, fine calculation, renewal and invalid transitions. If automated tests are not added, explain why and provide thorough API smoke-test evidence.
- Visually inspect main screens in a real browser: login, catalog, book detail, my loans, my fines, dashboard, approval queue, return processing, fine management, book management. Save screenshots under `docs/screenshots/p2/` with clear filenames. Screenshots are documentation assets; keep only useful, non-sensitive images.
- Check browser console for runtime errors.
- Clean up test-created records or clearly identify them. Final counts in report must be exact and reproducible.

## 9. Documentation

Update:

- `README.md`: P2 features, run commands, demo accounts, workflow summary, current limitations.
- `docs/architecture.md`: loan workflow, state machine, transaction/concurrency approach, notification/audit design.
- `docs/database.md`: loan/fine/notification/audit relationships and status values.
- `docs/api.md`: create or update with P2 endpoints, roles, request/response examples and error codes.
- `CONTEXT.md`: current state after P2.
- `REPORT.md`: detailed P2 report.

Documentation must be truthful. Do not claim reservations, Excel import, reports or online payment are complete if they are not.

## 10. Git and report workflow

- Work on branch `main`.
- Keep one current `prompt.md`; do not create `prompt-p2.md`.
- `AGENTS.md`, `CONTEXT.md`, `prompt.md` and `REPORT.md` are temporary AI workflow files. Commit them during development for continuity; final cleanup will remove them before submission.
- Write `REPORT.md` with:
  1. Phase and summary.
  2. Environment and versions.
  3. P1 issues fixed.
  4. What was implemented.
  5. Files/folders created or changed.
  6. Database/schema changes and seed state with exact counts.
  7. API endpoints implemented.
  8. Front-end screens implemented.
  9. Business-rule and state-transition details.
  10. How to run locally.
  11. Demo accounts.
  12. Verification commands and actual results, including API smoke tests and automated tests.
  13. Screenshots/visual-check notes.
  14. Known limitations, unfinished items and risks.
  15. Recommended next phase.
  16. Commit hash and push result.
- Commit code, docs, screenshots, `AGENTS.md`, `CONTEXT.md`, `prompt.md` and `REPORT.md` in one clear P2 commit, for example `feat: implement borrowing return and fine workflow (P2)`.
- Push to GitHub. Do not amend a pushed commit. Do not force-push.
- In your final chat reply, paste the full `REPORT.md` content and include commit hash and push result. If too long, paste in consecutive messages without omitting sections.

## 11. Acceptance criteria for P2

P2 is accepted only if:

- `AGENTS.md` and `CONTEXT.md` exist, are concise and accurate.
- Student can register, cancel, renew and view loans/fines with real data.
- Librarian/Admin can approve/reject, confirm pickup, process return and record/waive fines.
- Eligibility, max-book, overdue and unpaid-fine blocks are enforced on the server.
- Copy availability and loan/fine states remain consistent after every transition.
- Overdue fine calculation is correct and stored historically.
- Notifications and audit logs are created for key events.
- Role/ownership restrictions are verified.
- Back-end and front-end builds pass; dev-server issue is fixed or precisely diagnosed.
- Main screens are visually inspected with screenshots saved.
- Code is readable enough for the student to explain in a course defense.
- `REPORT.md` is detailed, truthful and pushed with the code.
