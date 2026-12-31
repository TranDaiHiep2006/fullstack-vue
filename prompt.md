# P4 — Excel Import, Reports, Lost/Damaged Handling, Loan Rules and Audit

You are the implementation agent for this repository. Read `AGENTS.md`, `CONTEXT.md`, then this entire `prompt.md` before writing code. Complete Phase P4, verify it by actually running the applications and visually inspecting screens, update `CONTEXT.md`, write `REPORT.md`, commit everything, and push to GitHub.

Do not ask questions unless a real blocker makes implementation impossible. For minor choices, use the defaults in this prompt and record the decision in `REPORT.md`.

## Communication language and final message

- Write every chat message, progress update, background-task summary, question and final reply in **English**. Do not switch to Chinese or Vietnamese in chat, even if tool output, code comments or UI text use another language.
- The product UI remains Vietnamese. User-facing error messages in the application remain Vietnamese. This English rule applies to agent-to-owner chat communication.
- Do not end with only a short background-task notice such as “task finished, no further action needed.” That makes the owner think something failed or was left unfinished.
- Your final chat reply must be a detailed completion summary in English, followed by the full `REPORT.md` content. The summary must clearly state:
  1. Phase name and whether it is complete, partially complete or blocked.
  2. Main features implemented.
  3. P3 issues fixed.
  4. Verification actually run: builds, automated tests with pass/fail counts, API smoke tests, dev-server check and visual inspection.
  5. Screenshot folder and confirmation that actual pixel dimensions are listed in `REPORT.md`.
  6. Demo-data/count status after cleanup.
  7. Known limitations or unfinished items, stated plainly.
  8. Commit hash, branch and push result.
  9. Recommended next phase.
- If a background task finishes after the main work, send a clear English follow-up explaining what the task was, whether it succeeded, and whether any action is still needed. Never leave only an unexplained foreign-language background-task message as the final visible update.
- Update `AGENTS.md` with this communication rule so future phases also use English in chat and end with a detailed completion summary.

## 0. Repository policy

This is a university assignment. Temporary AI workflow files are `AGENTS.md`, `CONTEXT.md`, `prompt.md` and `REPORT.md`. Keep and commit them during development for phase continuity. They must be removed in the final cleanup phase before submission. Do not delete them in P4.

Only commit project files, useful documentation/screenshots and temporary workflow files. Never commit secrets, local settings, build output, dependency folders, database files, temporary scripts, raw logs or machine-specific paths.

## 1. Current state

Repository: `TranDaiHiep2006/fullstack-vue`

P3 commit: `a23a530 feat: add reservations reader management and polish UI (P3)`

Implemented: catalog/detail/management, borrow registration, approval/rejection, pickup, renewal, return, overdue fines, payment/waiver, reservations FIFO, reader management, notifications, audit logs, automated xUnit tests 8/8.

## 2. P3 issues that must be fixed first

The owner reviewed the actual P3 screenshot files. Fix these before claiming visual polish is complete:

1. **Screenshot dimensions do not match the report.** Report claimed desktop 1440×900 and mobile 390×844, but every PNG in `docs/screenshots/p3/` is actually 962×965, including the two mobile screenshots. Retake screenshots with verified pixel dimensions. In `REPORT.md`, list each screenshot filename with its actual width×height read from the file. Do not claim a viewport size that the saved file does not prove.
2. **Screenshots are cropped/shifted.** Several P3 images show large gray margins, content cut off on the right, missing sidebar/topbar context, and tables ending abruptly. Determine whether this is only screenshot tooling or a real layout overflow. Fix real overflow; capture full viewport images that show the complete screen without cropping.
3. **Test data is visible in product screenshots.** P3 screenshots show `P3 Smoke Book 333a1c`, `P3 Reader A/B`, `P3 Smoke Librarian`, `P3 Renew Book` and similar records. Demo screenshots must show clean seeded data only. Provide a safe, documented way to reset/reseed a demo database or remove clearly marked smoke-test records without deleting owner data silently. Before screenshots, verify no `P3 Smoke`, `P3 Reader`, `P3 Renew` or locked smoke accounts appear in catalog/readers/reservations/dashboard.
4. **Counts disagree.** P3 report/dashboard/readers show different totals: books 63 vs 64 depending on timing, users 34 on dashboard vs 41 in readers. Unify count definitions and labels. Dashboard, readers page, catalog and report must explain the same numbers: total titles, active titles, total copies, available copies, total accounts, active readers, locked accounts. No unexplained mismatch.
5. **Daily fine fallback still hard-codes 5000 in front-end state.** Initial UI state may use a neutral loading value, but displayed fine preview must come from `LoanRule` API. If the rule cannot load, show an error instead of silently using 5,000đ.
6. **Book detail eligibility panel is too dominant/orange.** Make eligibility calm and readable: pass/fail checklist with semantic colors, block reasons concise, borrow/reserve action clear. Do not show a large warning block when the user is eligible.
7. **Catalog/manage tables still feel cramped in screenshots.** Verify at true 1440px width. Titles/authors must be readable, actions visible, filters aligned, pagination clear, no right-edge cropping.

## 3. P4 objective

Add the next useful library functions gradually:

1. Excel import for books and physical copies, with template download, preview, validation and import result report.
2. Reports and export for loans, returns, overdue books, fines and inventory.
3. Lost/damaged book handling.
4. Loan-rule settings UI for Admin.
5. Audit-log viewer for Admin/Librarian.
6. Demo-data reset/cleanup tooling and count consistency.

Final submission cleanup is a later phase. Do not delete temporary AI workflow files in P4.

## 4. Excel import

Implement book/copy import end to end.

Requirements:

- Librarian/Admin can download an `.xlsx` template with Vietnamese headers, example rows and notes.
- Librarian/Admin can upload `.xlsx` and optionally `.csv` if straightforward. Validate file type, size limit and sheet structure.
- Preview before committing: parsed rows, valid/invalid counts, row-level errors and warnings.
- Import modes: create new titles only; update existing title by ISBN; add copies to existing title. Default safe mode must not overwrite existing data silently.
- Fields: title, author, ISBN, category, publisher, publication year, language, page count, description, shelf location, copy codes or copy quantity, copy condition/status.
- Validation: required title/author/ISBN/category, ISBN format/uniqueness, year range, page count positive, category exists or explicit create-category option, copy code uniqueness, duplicate rows inside file, duplicate ISBN/copy code against database.
- Transaction behavior: either all valid rows import and invalid rows are reported, or whole file rolls back. Choose one, document it, and make UI wording match. Preferred for course demo: import valid rows, skip invalid rows, return detailed result. No partial copy creation for a failed book row.
- Import result: created titles, updated titles, created copies, skipped rows, error list with row number/field/message. Allow downloading error report as Excel/CSV if feasible.
- Audit import events with actor, filename, counts and mode. Do not store uploaded file permanently unless needed; if stored, keep it out of Git and document retention.
- Front-end import page/dialog in Book Management: template download, file picker/drag-drop, preview table, mode selection, confirm import, result summary and error table.
- Include a small sample import file in docs or generated template only; do not commit large binary fixtures unless useful and small.

Use a maintained Excel library compatible with .NET 8. Document package and license. Do not use unsafe macros or execute uploaded content.

## 5. Reports and export

Implement reports from real database data. No fake charts or invented totals.

Reports:

- Loans by month: registrations, approvals, pickups/borrows, returns, overdue returns.
- Current overdue list: student, book, copy, due date, overdue days, estimated fine.
- Fine report: unpaid/paid/waived counts and amounts by month/status.
- Inventory report: titles/copies by category, available/borrowed/reserved/repair/lost/damaged/withdrawn.
- Most borrowed books and most active readers for a selected period.
- Reservation report: waiting/ready/fulfilled/cancelled/expired counts and average wait if data supports it.

UI:

- Staff reports page with date-range filters, summary cards linked to detail tables, simple bar/line charts only from real aggregated data, and tables below charts.
- Export current report/detail table to Excel and/or CSV. Export must respect filters and role permissions.
- Print-friendly view for overdue list and fine report if feasible.
- Empty states when no data in selected period.

API:

- Aggregated report endpoints with date range and category/status filters.
- Export endpoints returning file download with safe filename and content type.
- Librarian/Admin only. Student cannot access reports/exports.
- Report totals must reconcile with dashboard/list counts for the same filters.

## 6. Lost/damaged handling

Implement lost/damaged workflow.

Rules:

- Librarian/Admin can mark a borrowed copy as lost or damaged during return processing or from loan detail.
- Lost book: loan closes as `Lost` or equivalent documented state, copy becomes `Lost`, student receives notification, audit log is written.
- Damaged book: return is recorded, copy becomes `Damaged` or `Repair`, condition/note required, student notification/audit.
- Compensation/fine: create a separate fine/charge record with reason `Mất sách` or `Hư hỏng sách`, amount entered by staff or calculated from a documented rule. Do not reuse overdue daily rate as book price. If book replacement price is not in schema, add a nullable replacement price field to Book and seed realistic values, or require staff-entered compensation amount with reason. Document the choice.
- Overdue fine and lost/damaged compensation must be distinguishable in fine list/report.
- If a lost copy is later found, Admin/Librarian can mark it found/available with audit; do not automatically erase compensation history. Document whether paid compensation is refundable or only waivable by Admin.
- Reservation queue: when a borrowed copy is lost/damaged and no copy becomes available, do not assign that copy to reservations. If another copy is available, queue priority still applies.

UI:

- Return screen condition options: normal, damaged, lost, with compensation amount/reason fields when needed.
- Loan detail/staff loans action for mark lost where appropriate.
- Fine list shows charge type/reason clearly.
- Inventory/report counts include lost/damaged.

## 7. Loan-rule settings

Implement Admin loan-rule settings UI and API.

- Admin can view/update: max books, loan days, renewal days, max renewals, pickup window hours, daily fine, block on overdue, block on unpaid fine.
- Validation: positive integers, reasonable ranges, daily fine non-negative, pickup window positive.
- Changes apply to future registrations/approvals/pickups/renewals/fine calculations. Existing loans keep due dates; existing fines keep stored daily rate/amount.
- Audit rule changes with old/new values.
- Librarian can view rules read-only; Student sees relevant rules in borrow/reserve UI.
- Dashboard/settings page must show current rules from API, not hard-coded defaults.

## 8. Audit-log viewer

- Admin can view audit logs with filters: actor, action, entity type, date range, keyword.
- Librarian may view operational audit logs if documented; otherwise Admin only. Enforce on server.
- Detail view shows actor, action, entity, summary, timestamp and safe metadata. Never show passwords, tokens or secrets.
- Pagination and export CSV/Excel if feasible.
- Audit coverage must include P4 events: import, report export if appropriate, lost/damaged, loan-rule change, demo reset/cleanup.

## 9. Demo data reset and count consistency

Provide a safe way to return to clean demo data for screenshots/defense.

Options, choose and document one:

- Admin-only demo reset endpoint/UI with explicit confirmation, disabled outside Development unless a config flag enables it.
- CLI/script documented in README that drops/reseeds only the configured development database after confirmation.
- Cleanup command that removes only clearly marked smoke-test records by prefix/pattern and reports what it removed.

Safety:

- Never silently delete owner data.
- Require explicit confirmation and environment/config guard.
- Show counts before/after.
- After reset/cleanup, seeded demo accounts still work, catalog/readers/reservations contain no smoke-test names, dashboard/readers/catalog counts reconcile.
- Seed remains idempotent on a fresh database.

Unify count definitions in API/docs/UI:

- Total titles vs active titles.
- Total copies vs available copies.
- Total accounts vs active readers vs locked accounts.
- Active loans vs pending vs waiting pickup vs overdue derived.

## 10. Tests and verification

Extend automated tests. Existing xUnit tests must still pass.

Add tests for:

- Excel import validation: valid row, duplicate ISBN, duplicate copy code, missing category, invalid year, mixed valid/invalid file result.
- Report aggregation: loans/fines/inventory totals reconcile with seeded/test data.
- Lost/damaged: loan/copy states, compensation fine creation, reservation not assigned lost copy.
- Loan-rule update validation and future-only effect.
- Audit viewer authorization and filtering where feasible.
- Demo cleanup/reset guard: cannot run without confirmation/config; marked smoke records removed, seeded records remain.

Verification:

- Back-end build and tests pass; report exact test count.
- Front-end production build and dev server pass.
- API smoke tests with real HTTP calls for import preview/commit, report/export, lost/damaged, loan-rule update, audit list, demo cleanup/reset and role restrictions.
- Visual inspection with verified screenshot dimensions:
  - Desktop 1440×900: login, catalog, book detail borrow, book detail reserve, dashboard, import preview/result, reports, staff returns lost/damaged, loan-rule settings, audit logs, readers, manage.
  - Narrow/mobile 390×844: catalog and one table-heavy screen.
  - Save under `docs/screenshots/p4/`; list filename and actual pixel dimensions in report.
  - Screenshots must show clean demo data, complete viewport, no cropping, no smoke-test names, no `NaN`, no `undefined`, no unexplained English labels.
- Clean up test data through the new safe mechanism or identify it clearly. Final counts exact and reconciled.

## 11. Documentation

Update `README.md`, `docs/architecture.md`, `docs/database.md`, `docs/api.md`, `CONTEXT.md` and `REPORT.md`.

Document:

- Import template fields, modes, validation and transaction behavior.
- Report definitions and export behavior.
- Lost/damaged compensation rules.
- Loan-rule settings effect on existing loans/fines.
- Audit viewer permissions.
- Demo reset/cleanup safety and count definitions.
- Current limitations and final cleanup remaining.

## 12. Git and report workflow

- Work on branch `main`.
- Keep one current `prompt.md`; do not create `prompt-p4.md`.
- Temporary AI workflow files remain during development and will be removed in final cleanup.
- Write `REPORT.md` with:
  1. Phase and summary.
  2. Environment and versions.
  3. P3 screenshot/count/test-data issues fixed.
  4. What was implemented.
  5. Files/folders created or changed.
  6. Database/schema/seed/demo-reset state with exact reconciled counts.
  7. API endpoints implemented.
  8. Front-end screens implemented.
  9. Import/report/lost-damaged/loan-rule/audit business rules.
  10. Automated tests added and results.
  11. How to run locally, including import template and demo reset.
  12. Demo accounts.
  13. Verification commands and actual results.
  14. Screenshots with filename and actual pixel dimensions.
  15. Known limitations, unfinished items and risks.
  16. Recommended next phase.
  17. Commit hash and push result.
- Commit code, docs, screenshots, `AGENTS.md`, `CONTEXT.md`, `prompt.md` and `REPORT.md` in one clear P4 commit, for example `feat: add import reports lost-book handling and settings (P4)`.
- Push to GitHub. Do not amend a pushed commit. Do not force-push.
- In your final chat reply, first write the detailed English completion summary required in “Communication language and final message”, then paste the full `REPORT.md` content and include commit hash and push result. If too long, paste in consecutive messages without omitting sections. Do not replace the detailed summary with a short background-task completion notice.

## 13. Acceptance criteria for P4

P4 is accepted only if:

- Screenshot dimensions and content are truthful, complete and clean of smoke-test data.
- Dashboard/catalog/readers/report counts reconcile with documented definitions.
- Excel import preview/validation/commit/result works with real files.
- Reports/exports use real data and reconcile with lists/dashboard.
- Lost/damaged workflow updates loan/copy/fine/reservation states correctly.
- Admin can update loan rules safely; existing loans/fines keep history.
- Audit logs are viewable with correct permissions and no secrets.
- Demo reset/cleanup is safe, guarded and documented.
- Automated tests pass and cover new rules.
- Back-end/front-end builds and dev server pass.
- Code remains readable for course defense.
- `REPORT.md` is detailed, truthful and pushed with the code.
