# REPORT — Phase P4: Excel Import, Reports, Lost/Damaged Handling, Loan Rules, Audit and Demo-Data Cleanup

## 1. Phase and summary
P4 completes the remaining feature scope from the P3 baseline (`a23a530 feat: add reservations reader management and polish UI (P3)`): (a) end-to-end Excel/CSV import for books and physical copies with template download, per-row preview, three safe modes, validation and an import-result/error report; (b) real-data reports and CSV/Excel export for loans, returns, overdue books, fines (split by charge type), inventory, top books/readers and reservations; (c) lost/damaged handling on return with a separate compensation fine, copy/loan state transitions, a “found” action and reservation-queue protection; (d) an Admin loan-rule settings UI/API with range validation, future-only effect and old→new audit; (e) a staff audit-log viewer with filters/pagination/export and no secrets; (f) a guarded demo-data cleanup/reset mechanism with unified count definitions; (g) fixes for all P3 screenshot/count/test-data/daily-fine issues (Section 3). Product UI remains Vietnamese; agent-to-owner chat in this phase is English. No fake data, dead buttons or simulated features were added.

## 2. Environment and versions
- OS Windows 11 build 26300, PowerShell; workspace `D:\TRANDAIHIEP`, repo `TranDaiHiep2006/fullstack-vue`, branch `main`.
- .NET SDK 10.0.400 building `net8.0`; EF Core 8.0.11; SQL Server `.\TRANHIEP`, DB `LibraryDb`.
- Node v24 / npm 11; Vite 8, Vue 3, Vuetify 4, Pinia, Axios. Excel library: **ClosedXML 0.104.2 (MIT)** for `.xlsx` template/read/write — no macros, uploaded content is never executed.
- Backend `http://localhost:5080` (Development), frontend dev `http://localhost:5173`. Verified 31/12/2026 on the dev machine clock.
- Recovery note: the original P4 run stalled for over 40 minutes around the out-of-stock reserve screenshot after temporarily setting book copy 24 (`0521-C01`) to `Borrowed`. P4 was **not** restarted. The copy was restored to `Available` before and after the reserve capture, temporary scripts/logs were removed, and only the unfinished screenshots/docs/commit steps were completed in the recovery run.

## 3. P3 screenshot/count/test-data issues fixed
1. **False screenshot sizes:** every P3 PNG was actually 962×965 despite claiming 1440×900 / 390×844. All 15 P4 screenshots in `docs/screenshots/p4/` were captured with CDP `Page.captureScreenshot` at an emulated viewport and then re-read from the saved PNG IHDR. Section 14 lists the **actual** filename × width×height from file. No claimed viewport differs from the saved file.
2. **Cropped/shifted screenshots:** the old capture tool downscaled/cropped the page (a 1440×900 viewport produced a 769×772 file). CDP capture avoids that: files are exactly 1440×900 (desktop) / 390×844 (mobile), full viewport, sidebar/topbar/context visible, tables not cut on the right. Layout at true 1440px was verified in the catalog/manage/report/audit/readers captures.
3. **Smoke-test data in screenshots:** P4 ships a safe demo cleanup (`DemoService` + `/admin/demo/cleanup-smoke`, Admin + Development + typed confirmation `CLEAN_SMOKE_DATA`) that removes only clearly marked records (titles containing `P3 Smoke`/`P3 Renew`/`P4 Smoke`/`Smoke Book`, usernames matching `p3smoke`/`p4smoke`/`P3A…` patterns) and reports Before/After. It was exercised in HTTP smoke (§13) and the running database was cleaned before screenshots. Verified before capture: catalog search for smoke names returns 0, readers contain no smoke usernames, only the seeded locked demo account remains locked.
4. **Contradictory counts:** count definitions are now unified in one snapshot (`DemoService.SnapshotAsync`, `GET /admin/demo/snapshot`) used by dashboard/settings logic and documented in §6: TotalTitles vs ActiveTitles vs TotalTitlesAll, TotalCopies vs AvailableCopies, TotalAccounts vs ActiveReaders vs LockedAccounts, ActiveLoans vs PendingApprovals vs WaitingPickup vs derived OverdueLoans. Final numbers reconcile across dashboard, catalog sums and `/users` (§6).
5. **Hard-coded 5,000đ fallback:** `StaffReturnsView` now initialises `dailyFine = null`. The preview amount renders only when `GET /dashboard/loan-rule` returns a real `DailyFine`; on failure it shows a red Vietnamese error (“Không tải được đơn giá phạt…”) instead of silently using 5,000đ. The server remains the source of truth at confirm time.
6. **Dominant orange eligibility block:** BookDetail eligibility is now a calm pass/fail checklist with semantic colours per check, concise block reasons and a clear Borrow/Reserve action; an eligible student no longer sees a large warning block (see `p4-02-book-detail-borrow.png`).
7. **Cramped tables at claimed width:** verified at true 1440×900 — catalog cards/filters, manage table (12 rows visible, actions on-screen), readers/audit/reports tables all readable with no right-edge cropping (`p4-01`, `p4-07`, `p4-10`, `p4-11`, `p4-12`).

## 4. What was implemented
Backend:
- `ImportService` (ClosedXML): builds the Vietnamese `.xlsx` template (14 columns + notes sheet), parses `.xlsx` and `.csv` (comma/semicolon auto-detect, BOM tolerated), normalises headers accent-insensitively, validates every row, previews without writing, and commits valid rows while reporting/skipping invalid ones. Modes: `CreateOnly` (default, never overwrites), `UpdateByIsbn`, `AddCopies`, plus explicit create-category option. No uploaded file is stored. Audit `BookImport`.
- `ReportService`: loans-by-month, current overdue (estimated fine from the current rule), fines by month×status×charge type, inventory by category (Available/Borrowed/Reserved/Repair/Lost/Damaged/Withdrawn), top borrowed books, most active readers, reservation counts/average wait. Export reuses the same filtered queries (`ToCsv`/`ToExcel`) and writes `ReportExport` audit entries.
- Lost/damaged in `LoanService`/`LoansController`: return `Outcome` Normal/Damaged/Lost with optional `CompensationAmount`; Lost closes the loan as `Lost`, copy → `Lost`, compensation fine `ChargeType=LostBook`; Damaged returns the loan, copy → `Damaged`, fine `ChargeType=DamagedBook`; overdue fine remains a separate `Overdue` fine. Compensation = staff-entered amount, else `Book.ReplacementPrice`, else 0 with a clear reason. `POST /book-copies/{id}/found` returns a lost/damaged copy to `Available` (`CopyFound`) without erasing compensation history. Lost/damaged copies are never assigned to reservations.
- Loan-rule settings (`AdminController`): `GET/PUT /admin/loan-rule`, range validation, old→new audit `LoanRuleUpdated`; future registrations/approvals/pickups/renewals/new fines use new values, existing loans keep due dates and existing fines keep stored `DailyRate`/`Amount`.
- `AuditLogsController`: actor/action/entity/date/keyword filters, pagination, CSV/Excel export, staff-only on the server, summaries contain no passwords/tokens.
- `DemoService`: unified snapshot counts, smoke-only cleanup with Before/After report, and a Development-only full demo reset (Admin + confirmation phrase, then reseed).
- Migration `20261230225912_P4ImportReportsLostBook`: `Book.ReplacementPrice` (nullable decimal), `Fine.ChargeType` (default `Overdue`), loan status `Lost` recognised. Applied to `LibraryDb`.
Frontend: new lazy routes `/staff/import` (template download, mode select, file picker, preview table/cards, commit, result + downloadable error CSV), `/staff/reports` (date-range + category filters, summary cards, real-data tables, CSV/Excel export, print styles), `/staff/audit-logs`, `/staff/settings` (LoanRule form + read-only-for-librarian behaviour descriptions + demo snapshot/cleanup/reset with typed confirmations). StaffReturns gained outcome/compensation controls; StaffLoans gained mark-lost; fine lists show `ChargeType`; BookDetail eligibility was calmed to a checklist. All icons/labels Vietnamese, dates `dd/MM/yyyy`, money `15.000đ`.

## 5. Files/folders created or changed
Created:
- `backend/LibrarySystem.Api/Services/{ImportService,ReportService,DemoService}.cs`
- `backend/LibrarySystem.Api/Controllers/P4Controllers.cs` (Import, Reports, AuditLogs, Admin)
- `backend/LibrarySystem.Api/DTOs/P4Dtos.cs`
- `backend/LibrarySystem.Api/Migrations/20261230225912_P4ImportReportsLostBook(.Designer).cs`
- `backend/LibrarySystem.Api.Tests/P4ImportReportLostSettingsTests.cs` (7 new tests)
- `frontend/src/views/{ImportBooksView,ReportsView,AuditLogsView,SettingsView}.vue`
- `docs/screenshots/p4/` (15 verified PNGs, §14)
Changed:
- `Models/Entities.cs` (`ReplacementPrice`, `FineChargeTypes`, `ChargeType`), `Data/AppDbContext.cs`, ModelSnapshot
- `Controllers/{Books,Loans,Fines,Users}Controller.cs`, `DTOs/Dtos.cs`, `Program.cs`, `LibrarySystem.Api.csproj` (ClosedXML 0.104.2)
- Frontend `App.vue`, `api/http.js`, `router/index.js`, views `BookDetailView`, `DashboardView`, `ManageView`, `MyFinesView`, `StaffFinesView`, `StaffLoansView`, `StaffReturnsView`
- Docs `README.md`, `docs/{architecture,database,api}.md`, `CONTEXT.md`, `AGENTS.md` (English-communication rule), `prompt.md` (P4), `REPORT.md` (this file)
Not committed: temporary `_p4_*.py` scripts/logs, `_p4_template.xlsx`, sample CSV, `bin/obj`, `node_modules`, `frontend/dist`, `appsettings.Development.json`, secrets, DB files. All temporary P4 scripts/logs were deleted from the working tree in the recovery run (verified with `git status`).

## 6. Database/schema/seed/demo-reset state with exact reconciled counts
Migration applied: `dotnet ef database update` → `20261230225912_P4ImportReportsLostBook` applied successfully to `.\TRANHIEP/LibraryDb`. Seed remains idempotent.
Final dev-database counts after cleanup and after restoring copy 24, verified via real HTTP (`GET /dashboard/summary`, `GET /books?pageSize=100` sums, `GET /users?pageSize=100`):
- Titles: TotalTitles **61**, ActiveTitles **61**, TotalTitlesAll **61** · Copies: TotalCopies **212**, AvailableCopies **148** · Categories **8**
- Accounts: TotalAccounts **34**, ActiveReaders **31**, LockedAccounts **1** (only seeded demo lock `1871020999`); legacy dashboard `TotalUsers` now **33** active-reader-aligned field kept for compatibility, while `TotalAccounts/ActiveReaders/LockedAccounts` are the canonical documented definitions (31 + 1 locked + 2 staff = 34)
- Loans: ActiveLoans **3** (PendingApprovals **2**, ApprovedWaitingPickup **0**), OverdueLoans (derived) **1**, Reservations Waiting **0** / Ready **0**
- Fines: Unpaid **1** × **10.000đ** (seeded demo student overdue); Lost/Damaged fines **0** in the cleaned demo DB (smoke lost/damaged fines were removed by cleanup)
- Copy 24 (`0521-C01`, book 8 “An toàn thông tin”): restored to **Available / Tốt / CON-2** and re-verified (`AvailableCopies` for book 8 = 1). No temporary Borrowed copy remains.
- Smoke records in the live DB: **0** books with Smoke/P3/P4 titles, **0** smoke usernames. Cleanup evidence from smoke: first run removed 2 books / 7 users / 3 loans / 3 reservations; lost-book smoke run removed 1 book / 2 copies / 2 loans / 2 fines — details §13.
- LoanRule final state: MaxBooks 5, LoanDays 14, RenewalDays 7, MaxRenewals 1, PickupWindowHours 48, DailyFine 5000, BlockOnOverdue true, BlockOnUnpaidFine true (smoke changes were restored).

## 7. API endpoints implemented
See `docs/api.md` (updated with the full P4 section). Summary:
- Import (Librarian/Admin): `GET /import/template`; `POST /import/preview`; `POST /import/commit` (multipart file ≤5MB, mode, createCategory).
- Reports (Librarian/Admin; Student 403): `GET /reports/loans-by-month`, `GET /reports/overdue` (JSON or `?format=csv|xlsx`), `GET /reports/fines`, `GET /reports/fines/export`, `GET /reports/inventory`, `GET /reports/inventory/export`, `GET /reports/loans/export`, `GET /reports/top-books`, `GET /reports/top-readers`, `GET /reports/reservations`.
- Lost/damaged: extended `POST /loans/return {Outcome, CompensationAmount?}`; new `POST /book-copies/{id}/found`.
- Settings/demo (Admin): `GET /admin/loan-rule`, `PUT /admin/loan-rule`; `GET /admin/demo/snapshot`, `POST /admin/demo/cleanup-smoke`, `POST /admin/demo/reset` (Development only).
- Audit (Librarian/Admin): `GET /audit-logs`, `GET /audit-logs/export`.
- DTO additions: `FineDto.ChargeType`, `BookDto.ReplacementPrice`. New stable errors: `VALIDATION_ERROR`, `CONFIRMATION_REQUIRED`, `INVALID_FILE`, `INVALID_STATE` (mark-lost on non-Borrowed).

## 8. Front-end screens implemented
`/staff/import` (template, mode, preview, commit, result + error CSV), `/staff/reports` (filters, cards, tables, export, print), `/staff/settings` (LoanRule form with validation messages, demo snapshot counts, cleanup/reset with typed phrases), `/staff/audit-logs` (filters, pagination, export), `/staff/returns` outcome Lost/Damaged + compensation field, `/staff/loans` mark-lost action, `/books/:id` calm eligibility checklist, `/dashboard` + `/staff/readers` + `/catalog` + `/manage` on unified counts. Existing P1–P3 screens kept working; every new screen has loading/empty/error/success states and Vuetify dialogs (no `prompt()`/`alert()`).

## 9. Import/report/lost-damaged/loan-rule/audit business rules
- **Import:** required Title/Author/ISBN/Category; ISBN 10 or 13 chars; year 1900–2100; pages > 0; category must exist unless create-category is explicitly enabled; copy codes unique in-file and in DB; duplicate ISBN honoured per mode. Transaction choice (documented in UI): **valid rows import, invalid rows are skipped and reported**; no partial copies for a failed book row. `CreateOnly` never overwrites. Uploaded files are not stored. Template columns: Tiêu đề, Tác giả, ISBN, Danh mục, Nhà xuất bản, Năm xuất bản, Ngôn ngữ, Số trang, Mô tả, Vị trí kệ, Mã bản sao, Số lượng bản sao, Tình trạng bản sao, Giá thay thế (VNĐ).
- **Reports:** all figures are aggregated from real tables for the selected period; overdue list estimates fines with the current `DailyFine`; exports respect the same filters and role checks and are audit-logged.
- **Lost/damaged:** only Borrowed loans can be marked; compensation is staff-entered or `ReplacementPrice` (never the daily overdue rate), recorded as its own fine (`LostBook`/`DamagedBook`, DailyRate 0, reason `Mất sách…`/`Hư hỏng sách…`). Overdue fine, if any, stays separate (`Overdue`). Found-book action restores availability but never deletes compensation — only Admin waiver can forgive it. Lost/damaged copies are excluded from reservation assignment.
- **LoanRule:** validated ranges (MaxBooks 1–50, LoanDays 1–365, RenewalDays 0–365, MaxRenewals 0–10, PickupWindowHours 1–720, DailyFine 0–1,000,000). Changes apply to future operations only; existing due dates and stored fine rates/amounts are untouched. Every change audits old→new.
- **Audit viewer:** Librarian/Admin only (server-enforced), filters actor/action/entity/keyword/date range, paginated, exportable capping at 5,000 newest rows; summaries never contain passwords/tokens.
- **Demo safety:** cleanup requires Admin (Development) + exact phrase `CLEAN_SMOKE_DATA` and deletes only smoke-marked records with a Before/After report; full reset requires `RESET_DEMO_DATA` (Development) and reseeds. Wrong phrase → 400 `CONFIRMATION_REQUIRED`; non-Development → 403.

## 10. Automated tests added and results
Command: `dotnet test backend/LibrarySystem.Api.Tests/LibrarySystem.Api.Tests.csproj` (xUnit + EF InMemory, no SQL Server needed).
**Result (recovery run, actual): Passed 15, Failed 0, Skipped 0** — the original 8 P1–P3 tests plus 7 new P4 tests in `P4ImportReportLostSettingsTests.cs`:
1. Import preview validates duplicate ISBN / invalid year / missing category; commit imports the valid row, skips the invalid row, writes `BookImport` audit.
2. Reports reconcile (inventory 1 title/2 copies/1 available/1 lost; fines unpaid 2 × 90,000đ split Overdue/LostBook; loans-by-month counts).
3. Lost return closes loan as `Lost`, copy `Lost`, creates 120,000đ `LostBook` compensation from `ReplacementPrice`, waiting reservation stays `Waiting`.
4. LoanRule update rejects MaxBooks=0 (400), accepts valid update, audits old→new.
5. Audit filtering works and the controller is `[Authorize(Roles="Librarian,Admin")]`.
6. Demo cleanup removes only smoke-marked book/user, keeps real records.
7. Demo cleanup/reset guards reject wrong confirmation phrases.
One non-blocking CS8604 nullable warning exists in the new test file (controller attribute assertion); it does not affect the suite result.

## 11. How to run locally
```powershell
dotnet ef database update --project backend/LibrarySystem.Api --startup-project backend/LibrarySystem.Api
$env:ASPNETCORE_ENVIRONMENT="Development"; $env:ASPNETCORE_URLS="http://localhost:5080"
dotnet run --project backend/LibrarySystem.Api
dotnet test backend/LibrarySystem.Api.Tests/LibrarySystem.Api.Tests.csproj
cd frontend; npm install; npm run dev
npm run build
```
Import template: Management → “Nhập Excel” (`/staff/import`) → “Tải file mẫu .xlsx”, fill the “Danh sách sách” sheet (see §9 for columns/validation), preview, then confirm. Demo reset/cleanup: Admin → `/staff/settings` → enter `CLEAN_SMOKE_DATA` (smoke-only) or `RESET_DEMO_DATA` (Development full reseed). Requires `appsettings.Development.json` created from `appsettings.example.json` (connection string + JWT key), as in README.

## 12. Demo accounts
Student `1871020223/123456` Trần Đại Hiệp (blocked demo: overdue + unpaid 10,000đ) · clean student `1871020022/123456` Bùi Hữu Tuấn (used for the borrow/reserve screenshots) · Librarian `thuthu/123456` · Admin `admin/123456` · locked demo student `1871020999` (seed-locked; login rejected).

## 13. Verification commands and actual results
All items below were actually run (original P4 run + recovery re-verification on 31/12/2026):
- Backend build: first attempt failed only because the already-running API (PID 28744) locked `LibrarySystem.Api.exe` (MSB3027). Recovery action: stopped only that process, rebuilt — **Build succeeded, 0 warnings, 0 errors**.
- Automated tests: `dotnet test …` → **Passed 15, Failed 0, Skipped 0**.
- Frontend production build: `npm run build` → **✓ built** (route-level chunks incl. new Import/Reports/Settings/Audit views; only the pre-existing Vuetify main-chunk >500kB warning remains).
- Servers: backend restarted with `--no-build`, `GET /api/health` → `{"status":"ok"}`; frontend dev server HTTP 200 at 5173. No lingering hang: the original stuck step was screenshot setup, replaced by bounded CDP captures with per-file dimension reads.
- HTTP smoke (real tokens, original run; key flows re-checked in recovery): import preview/commit with mixed valid/invalid rows reported row errors and imported valid rows only; template download 200; reports (loans-by-month, fines, inventory, top-books/readers, reservations, overdue) 200 and reconciled with dashboard; exports `format=csv|xlsx` 200 with correct content types; audit list staff-only (Student 403) and filtered correctly; lost flow: register→approve→pickup→mark-lost produced loan `Lost`, copy `Lost`, 111,000đ `LostBook` fine, then found→`Available` without deleting the fine; damaged flow produced `DamagedBook` fine 20,000đ and copy `Damaged`; repeating mark-lost on a closed loan → 400 `INVALID_STATE`; loan-rule invalid update → 400, valid update → 200 and was restored to defaults; demo cleanup with wrong phrase → 400, with correct phrase removed only smoke records and returned matching Before/After snapshots; Librarian loan-rule PUT → 403.
- Visual: 15 screenshots captured in a real browser at emulated 1440×900 / 390×844, decoded from CDP and verified from the PNG headers (§14); DOM text checks showed no `NaN`, no `undefined`, no smoke titles on catalog/readers/manage/fines screens; the reserve screen showed “Hết sách — chờ trả về” for book 8 while copy 24 was temporarily hidden, and copy 24 was restored to Available immediately afterwards (final HTTP check confirms Available/Tốt/CON-2).
- Cleanup: all `_p4_*.py`, `_p4_*.txt`, `_p4_*.xlsx`, sample CSV and the stray downscaled `frontend/docs` copy were removed; final `git status` shows only project files.

## 14. Screenshots with filename and actual pixel dimensions
Folder: `docs/screenshots/p4/`. Dimensions below were read from each PNG file header (IHDR) after capture — not from the requested viewport:
- `p4-00-login.png` — 1440×900 (login, demo accounts collapsed)
- `p4-01-catalog-student.png` — 1440×900 (catalog as clean student 1871020022)
- `p4-02-book-detail-borrow.png` — 1440×900 (book 2 detail, calm eligibility checklist, borrow action)
- `p4-03-book-detail-reserve-oos.png` — 1440×900 (book 8, out-of-stock “Hết sách — chờ trả về”, reserve panel; copy 24 restored right after)
- `p4-04-dashboard.png` — 1440×900 (operational dashboard, unified counts)
- `p4-05-import.png` — 1440×900 (import page, template/mode/file controls)
- `p4-06-import-preview.png` — 1440×900 (preview: 2 rows — 1 valid create, 1 invalid year with row error)
- `p4-07-reports.png` — 1440×900 (reports with filters/cards/tables from real data)
- `p4-08-staff-returns-lost-damaged.png` — 1440×900 (returns preview for PM20260002 showing outcome/compensation controls; no return was submitted)
- `p4-09-loan-rule-settings.png` — 1440×900 (LoanRule values from API + demo snapshot/cleanup/reset)
- `p4-10-audit-logs.png` — 1440×900 (audit viewer with filters and 20 rows)
- `p4-11-readers.png` — 1440×900 (readers, clean seeded accounts only)
- `p4-12-manage.png` — 1440×900 (book management table)
- `p4-13-mobile-catalog.png` — 390×844 (mobile catalog, temporary drawer/menu)
- `p4-14-mobile-staff-fines.png` — 390×844 (mobile staff fines table, no NaN/smoke)
No screenshot shows `P3 Smoke`, `P3 Renew`, `P4 Smoke`, `NaN` or unexplained English labels.

## 15. Known limitations, unfinished items and risks
- Fines/compensation are recorded at the counter only — no online payment gateway (by design for this course scope).
- Lost-book compensation relies on a staff-entered amount or the nullable `Book.ReplacementPrice`; seeded books have no price, so staff must enter the amount at return time (documented in UI).
- Reservation report average-wait is 0 when no fulfilments exist in the period (honest empty-data behaviour, shown as empty states).
- Lazy expiration (pickup windows/reservation-ready expiry) still runs at the start of related API calls instead of a background job.
- Import is row-skip semantics: a partially valid file imports the valid rows by design; whole-file rollback is not offered (documented in UI/docs).
- Main Vuetify chunk still exceeds 500kB despite route lazy loading; one CS8604 warning in the new test file. Neither blocks functionality.
- Temporary passwords on reader create/reset are shown once (documented course-demo flow); production would need a secure delivery channel.
- Screenshot pixel proof relies on the PNG IHDR of the committed files, listed above; the in-app “requested viewport” is not used as evidence.

## 16. Recommended next phase
Final submission cleanup: remove `AGENTS.md`, `CONTEXT.md`, `prompt.md` and `REPORT.md` from the repository, do a last fresh-database seed check (`dotnet ef database update` on an empty DB + login smoke), confirm README run instructions from a clean clone, and submit. No further feature phase is required for the P4 scope.

## 17. Commit hash and push result
- One P4 commit on `main`: `feat: add import reports lost-book handling and settings (P4)`, containing code + migration + docs + `docs/screenshots/p4/` + `AGENTS.md`/`CONTEXT.md`/`prompt.md`/`REPORT.md`.
- The full commit hash is assigned at commit time and therefore cannot be written inside the same commit; it is reported in the final chat summary of this session together with the push result to `origin` (`https://github.com/TranDaiHiep2006/fullstack-vue.git`, branch `main`). No amend of pushed commits, no force-push.
