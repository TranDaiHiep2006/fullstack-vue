# P3 — Visual Polish, Reservations, Reader Management and Automated Tests

You are the implementation agent for this repository. Read `AGENTS.md`, `CONTEXT.md`, then this entire `prompt.md` before writing code. Complete Phase P3, verify it by actually running the applications and visually inspecting screens at desktop and narrow widths, update `CONTEXT.md`, write `REPORT.md`, commit everything, and push to GitHub.

Do not ask questions unless a real blocker makes implementation impossible. For minor choices, use the defaults in this prompt and record the decision in `REPORT.md`.

## 0. Repository policy

This is a university assignment. Temporary AI workflow files are:

- `AGENTS.md`
- `CONTEXT.md`
- `prompt.md`
- `REPORT.md`

Keep and commit them during development for phase continuity. They must be removed in the final cleanup phase before submission. Do not delete them in P3.

Only commit project files, useful documentation/screenshots and temporary workflow files. Never commit secrets, local settings, build output, dependency folders, database files, temporary scripts, raw logs or machine-specific paths.

## 1. Current state

Repository: `TranDaiHiep2006/fullstack-vue`

P2 commit: `649859d feat: implement borrowing return and fine workflow (P2)`

Implemented:

- ASP.NET Core 8 API + EF Core + SQL Server.
- Vue 3 + Vite + Vuetify 4 front-end.
- JWT roles Student, Librarian, Admin.
- Book catalog/detail/management.
- Borrow registration, eligibility checks, approval/rejection, pickup, cancellation, renewal, return, overdue fine, fine payment/waiver.
- Notifications and audit logs.
- `AGENTS.md`, `CONTEXT.md`, API/database/architecture docs.
- 12 screenshots in `docs/screenshots/p2/`.

The owner reviewed P2 screenshots. The workflow is functional, but the interface still needs serious visual polish before it looks like a finished university library system.

## 2. P2 visual and correctness issues that must be fixed first

Inspect the P2 screenshots yourself. They were captured at about 769px wide, so the permanent 224px sidebar squeezes content and tables. Fix the real layout, not only the screenshot size.

Required fixes:

1. **Staff fines shows `NaNđ`.** Cause visible in code: `unpaidTotal` already returns `fmtMoney(...)`, then the template calls `fmtMoney(unpaidTotal)` again. Fix this and search the whole front-end for double formatting, `NaN`, `undefined`, raw enum values and English UI labels.
2. **Staff returns hard-codes 5,000đ** in the preview calculation. Fine preview must use the current `LoanRule.DailyFine` from the API, never a hard-coded value. The server remains authoritative.
3. **Date inputs show `mm/dd/yyyy`.** Use a Vietnamese date-picker/input pattern consistently. Display dates as `dd/MM/yyyy`; do not leave browser-locale English placeholders in the UI.
4. **Profile shows role `Student` in English.** Map all roles/statuses/payment methods to Vietnamese labels everywhere.
5. **Tables are squeezed.** Book titles break into narrow columns, dates/status/actions are cramped, and horizontal scrolling is not obvious. Set sensible minimum column widths, allow controlled horizontal scroll, keep important columns readable, and use responsive card/list layouts where tables cannot fit.
6. **Sidebar behavior is not responsive enough.** On desktop keep a clear sidebar. On narrow screens collapse to icons or a temporary drawer with a menu button. Content must not be trapped in a narrow column beside a permanent sidebar.
7. **Catalog covers have tiny unreadable text.** Generated covers should look deliberate: readable title/author at detail size, clean thumbnail/initials/category mark in lists. Do not render miniature paragraphs.
8. **Book detail eligibility is below the fold in the screenshot.** On desktop, cover/metadata, description, eligibility and borrow action should be visible in a balanced layout without excessive scrolling. Copy table follows below.
9. **Dashboard cards are generic.** Make the dashboard operational: urgent queues first, counts linked to filtered lists, overdue/fine actions clear, loan rules secondary. Avoid eight equal decorative cards dominating the page.
10. **Login screen is plain and demo accounts are exposed too prominently.** Keep demo help discreet for course demo, improve balance, library identity, opening-hours/location facts and form polish without marketing hero or gradient.
11. **Screenshots must be retaken at desktop width.** Capture main screens at 1440×900 or similar, plus at least two narrow/mobile screenshots to prove responsive behavior. Replace or supplement P2 screenshots with `docs/screenshots/p3/`. Keep only useful non-sensitive images.
12. **Chunk size warning remains.** Add route-level lazy loading/code splitting where straightforward. Do not break routing/auth to chase bundle size.

Visual direction:

- Real Vietnamese university library operations system, calm and dense.
- White/neutral gray surfaces, deep green only as accent.
- No beige everywhere, no green on every chip/button/chart, no gradients/glassmorphism/emoji/marketing hero.
- Radius 6–8px, 1px borders, minimal shadow.
- Be Vietnam Pro or Inter, Vietnamese UI, mono only for codes/ISBN.
- Semantic status colors only.
- Tables fill available height where appropriate; avoid large blank lower halves.
- Every screen must have loading, empty, error and success feedback states.

## 3. P3 objective

After fixing P2 issues, add the next useful functions gradually:

1. Reservation queue for out-of-stock books.
2. Reader/user management for Librarian/Admin.
3. Automated back-end tests for core loan/fine/reservation rules.
4. Small operational improvements that make the existing workflow coherent.

Excel import, advanced reports/export and final submission cleanup are later phases. Do not fake them.

## 4. Reservation workflow

Implement reservations end to end.

Rules:

- Student can reserve a book title only when no copy is currently available for normal borrowing, unless a documented rule allows reserving while copies are available. Default: reservation is for out-of-stock titles.
- Student cannot reserve a title they already have pending/approved/borrowed, or already have an active reservation for.
- Student must be eligible in general: active account, card not expired, no overdue book, no unpaid fine, below max-book quota counting active loans plus ready reservations where appropriate. Document quota treatment.
- Reservation states: `Waiting`, `ReadyForPickup`, `Fulfilled`, `Cancelled`, `Expired`.
- Queue order is first-come-first-served by creation time.
- When a copy is returned or becomes available, assign it to the first waiting reservation for that title: copy becomes `Reserved`, reservation becomes `ReadyForPickup`, pickup deadline is now + pickup window from `LoanRule`, student receives notification.
- Student can view own reservations, queue position, status, pickup deadline and cancel waiting/ready reservations.
- Cancelling/expiring a ready reservation releases the copy to the next waiting reservation or back to Available.
- Librarian/Admin can view reservation queue by title/student/status, cancel a reservation with reason, and confirm pickup by converting a ready reservation into a borrowed loan.
- Pickup conversion must create a normal `Loan` in `Borrowed` state with due date from `LoanRule`, mark reservation `Fulfilled`, copy `Borrowed`, audit and notify.
- Renewal remains blocked when another student has a waiting/ready reservation for the title.
- Approval of a normal borrow registration must not jump ahead of a ready/waiting reservation queue for the same title. If copies are available but a queue exists, the queue gets priority.
- Lazy expiration is acceptable if consistent, but expired ready reservations must release copies to the next person during relevant API calls. Document the mechanism.

API endpoints, or equivalent REST design documented in `docs/api.md`:

- `POST /api/reservations` — Student creates reservation for a book.
- `GET /api/reservations/my` — Student list with queue position/status.
- `POST /api/reservations/my/{id}/cancel` — Student cancels own reservation.
- `GET /api/reservations` — Librarian/Admin queue with filters/pagination.
- `POST /api/reservations/{id}/cancel` — Librarian/Admin cancels with reason.
- `POST /api/reservations/{id}/pickup` — Librarian/Admin converts ready reservation to loan.
- Book detail/catalog DTOs should include reservation count and whether current student can reserve, already reserved, or should borrow normally.

Front-end:

- Book detail: if copies available, show borrow registration; if out of stock, show reserve button, queue length, eligibility/block reason and current reservation state.
- Student reservations page or section in My Loans: queue position, status, created date, pickup deadline, cancel action.
- Staff reservations page: queue table, filters, cancel dialog, pickup confirmation.
- Notifications for reservation ready, cancelled, expired and fulfilled.

Transactions/concurrency:

- Return, reservation assignment, cancellation, expiry and pickup conversion must be transactional.
- The same copy must not be assigned to two reservations/loans.
- Repeated calls must not duplicate loans, notifications or audit entries beyond the intended event.

## 5. Reader/user management

Implement reader management for Librarian/Admin and account administration for Admin.

Rules:

- Librarian/Admin can search readers by name, student code, class, faculty, status and role.
- Librarian/Admin can view reader detail: profile, card dates, active loans, pending registrations, reservations, overdue count, unpaid fine total and recent history.
- Librarian/Admin can create a student reader account with required fields and temporary password. Password must be hashed; never return it after creation except showing the temporary password once in the creation response/UI if that is the chosen course-demo flow. Document the choice.
- Librarian/Admin can update reader profile fields: full name, email, phone, class, faculty, card issue/expiry dates.
- Librarian/Admin can lock/unlock a reader card/account with reason. Locked/inactive students cannot log in or register/reserve/renew. Existing loans/fines remain visible and return/payment processing still works.
- Admin can create/update Librarian/Admin accounts and change roles. Librarian cannot create Admin or promote users.
- Admin can reset a user's password to a temporary password. Librarian may reset student passwords only if documented; otherwise Admin only.
- Prevent deleting users with history. Use deactivate/lock instead.
- Audit user creation, profile update, lock/unlock, role change and password reset. Never audit plain-text passwords.

API endpoints, or equivalent documented design:

- `GET /api/users` — Librarian/Admin, filters/pagination.
- `GET /api/users/{id}` — Librarian/Admin detail with summary/history.
- `POST /api/users` — Librarian/Admin for Student; Admin for staff roles.
- `PUT /api/users/{id}` — profile/card update with role restrictions.
- `POST /api/users/{id}/lock` and `POST /api/users/{id}/unlock` with reason.
- `POST /api/users/{id}/reset-password` — Admin, or Librarian for students if documented.
- Student must not access user-management endpoints.

Front-end:

- Staff readers page: searchable/filterable table, status chips, loan/fine summary, create/edit dialog, lock/unlock confirmation, reset-password dialog.
- Reader detail drawer/page: profile, card status, current loans/reservations/fines and recent history.
- Admin-only controls hidden for Librarian and enforced on server.
- Change-password UI for current user if not already present.

## 6. Automated tests

Add a back-end test project, for example xUnit, covering core rules without depending on the owner's SQL Server database.

Use EF Core InMemory or SQLite in-memory where appropriate. Tests must be deterministic and not require network access.

Cover at least:

- Eligibility blocks: quota, overdue, unpaid fine, duplicate title, expired card, inactive account.
- Fine calculation: return on due date = 0 days; 3 overdue days × daily rate; repeated return does not duplicate fine.
- Renewal: eligible renewal extends due date; second renewal blocked; overdue renewal blocked; reservation blocks renewal.
- Approval allocates one copy and prevents double allocation in the tested scenario.
- Reservation queue: out-of-stock reserve, return assigns copy to first waiting student, cancel/expire passes copy to next student, pickup converts reservation to loan.
- Authorization/ownership logic where feasible at service/controller level.

Refactor business logic into testable services if needed. Do not rewrite the whole back-end only for tests.

Report exact test command and result, including number passed/failed.

## 7. Data and seed consistency

- Seed remains idempotent.
- Add only the seed data needed to demo reservations/readers clearly: at least one out-of-stock title with waiting reservations, one ready reservation if coherent, locked reader example and readers with different loan/fine states.
- Counts in UI/report must match database/API.
- Clean up test-created records or identify them clearly. Final report counts must be exact.
- The owner's dev database may contain one extra P1 smoke-test book/copy. Do not silently delete owner data. Report fresh-seed counts separately from current dev-database counts if they differ.

## 8. Documentation

Update:

- `README.md`: P3 features, run/test commands, demo accounts, current limitations.
- `docs/architecture.md`: reservation queue, reader management, responsive UI approach, test strategy.
- `docs/database.md`: reservation/user status fields and relationships.
- `docs/api.md`: reservation/user endpoints, roles, errors and examples.
- `CONTEXT.md`: current state after P3.
- `REPORT.md`: detailed P3 report.

Documentation must be truthful. Do not claim Excel import, advanced reports or final cleanup are complete.

## 9. Verification

Actually run the project. At minimum:

- Back-end build succeeds.
- Automated tests pass; report count.
- Front-end production build succeeds.
- Front-end dev server starts on the expected port or exact blocker is diagnosed.
- API smoke tests with real HTTP calls:
  - Staff fines total no longer shows `NaNđ` in UI/API data path.
  - Return preview uses LoanRule daily fine.
  - Student reserves out-of-stock book; duplicate reservation blocked.
  - Return of a copy assigns it to first waiting reservation and notifies student.
  - Cancel/expire ready reservation passes copy to next waiting student or Available.
  - Staff pickup converts ready reservation to Borrowed loan.
  - Renewal blocked by reservation.
  - Librarian creates/updates/locks/unlocks student; locked student cannot log in/register.
  - Librarian cannot create/promote Admin; Admin can.
  - Student cannot access user/reservation staff endpoints or another student's data.
- Visual inspection with screenshots:
  - Desktop 1440×900: login, catalog, book detail with borrow action, book detail out-of-stock/reserve action, my loans, my reservations, my fines, dashboard, staff pending loans, staff reservations, staff returns, staff fines, readers, book management.
  - Narrow/mobile width: catalog and one table-heavy screen proving sidebar/table behavior.
  - Save under `docs/screenshots/p3/` with clear filenames.
  - Check for `NaN`, `undefined`, English labels, squeezed tables, blank lower halves, overlapping dialogs and console errors.
- Clean up test data or identify it. Final counts exact and reproducible.

## 10. Git and report workflow

- Work on branch `main`.
- Keep one current `prompt.md`; do not create `prompt-p3.md`.
- Temporary AI workflow files remain during development and will be removed in final cleanup.
- Write `REPORT.md` with:
  1. Phase and summary.
  2. Environment and versions.
  3. P2 visual/correctness issues fixed.
  4. What was implemented.
  5. Files/folders created or changed.
  6. Database/schema/seed state with exact counts.
  7. API endpoints implemented.
  8. Front-end screens implemented.
  9. Reservation and reader-management business rules.
  10. Automated tests added and results.
  11. How to run locally.
  12. Demo accounts.
  13. Verification commands and actual results.
  14. Screenshots/visual-check notes, including desktop and narrow widths.
  15. Known limitations, unfinished items and risks.
  16. Recommended next phase.
  17. Commit hash and push result.
- Commit code, docs, screenshots, `AGENTS.md`, `CONTEXT.md`, `prompt.md` and `REPORT.md` in one clear P3 commit, for example `feat: add reservations reader management and polish UI (P3)`.
- Push to GitHub. Do not amend a pushed commit. Do not force-push.
- In your final chat reply, paste the full `REPORT.md` content and include commit hash and push result. If too long, paste in consecutive messages without omitting sections.

## 11. Acceptance criteria for P3

P3 is accepted only if:

- P2 visual bugs are fixed, including `NaNđ`, hard-coded fine preview, English date/role labels, squeezed tables and non-responsive sidebar.
- Desktop screenshots look like a finished library operations system, not a squeezed template.
- Reservation queue works end to end with fair FIFO assignment and notifications.
- Reader management works with correct Librarian/Admin restrictions.
- Automated tests cover core loan/fine/reservation rules and pass.
- Back-end/front-end builds pass and dev server runs or blocker is precisely diagnosed.
- Role/ownership restrictions are verified.
- Code remains readable for course defense.
- `REPORT.md` is detailed, truthful and pushed with the code.
