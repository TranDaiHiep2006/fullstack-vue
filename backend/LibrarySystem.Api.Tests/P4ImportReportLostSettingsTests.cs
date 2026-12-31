using System.Security.Claims;
using System.Text;
using LibrarySystem.Api.Controllers;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using LibrarySystem.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace LibrarySystem.Api.Tests;

public class P4ImportReportLostSettingsTests
{
    private static async Task<(AppDbContext Db, LoanService Loans, ImportService Import, ReportService Reports, DemoService Demo)> NewAsync()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
        var db = new AppDbContext(opts);
        await db.Database.EnsureCreatedAsync();
        db.LoanRules.Add(new LoanRule { MaxBooks = 5, LoanDays = 14, RenewalDays = 7, MaxRenewals = 1, PickupWindowHours = 48, DailyFine = 5000, BlockOnOverdue = true, BlockOnUnpaidFine = true });
        db.Categories.Add(new Category { Name = "Công nghệ thông tin", Slug = "cntt", IsActive = true });
        await db.SaveChangesAsync();
        var loans = new LoanService(db);
        return (db, loans, new ImportService(db, loans), new ReportService(db), new DemoService(db, loans));
    }

    private static MemoryStream Csv(string body) => new(Encoding.UTF8.GetBytes("﻿" + body));

    private static void SetUser(ControllerBase c, int id, string role)
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Role, role)
        }, "test"));
        c.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } };
    }

    private sealed class DevEnv : Microsoft.AspNetCore.Hosting.IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
        public string WebRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
    }

    [Fact] public async Task Import_PreviewValidatesAndCommitSkipsInvalidRows()
    {
        var (db, _, import, _, _) = await NewAsync();
        var csv = Csv("Tiêu đề;Tác giả;ISBN;Danh mục;Năm xuất bản;Số trang;Mã bản sao\r\n" +
                      "\"Sách hợp lệ\";\"Tác giả A\";9786049990001;\"Công nghệ thông tin\";2023;300;\"9786049990001-C01\"\r\n" +
                      "\"Sách trùng ISBN\";\"Tác giả B\";9786049990001;\"Công nghệ thông tin\";2023;300;\"X-C01\"\r\n" +
                      "\"Sách năm sai\";\"Tác giả C\";9786049990002;\"Công nghệ thông tin\";1800;300;\"Y-C01\"\r\n" +
                      "\"Sách thiếu danh mục\";\"Tác giả D\";9786049990003;\"Danh mục không có\";2023;300;\"Z-C01\"\r\n");
        var preview = await import.PreviewAsync(csv, ".csv", "test.csv", "CreateOnly", false, default);
        Assert.Equal(4, preview.TotalRows);
        Assert.Equal(1, preview.ValidRows);
        Assert.Equal(3, preview.InvalidRows);
        Assert.Contains(preview.Rows[1].Errors, e => e.Field == "Isbn");
        Assert.Contains(preview.Rows[2].Errors, e => e.Field == "PublicationYear");
        Assert.Contains(preview.Rows[3].Errors, e => e.Field == "Category");

        var csv2 = Csv("Tiêu đề;Tác giả;ISBN;Danh mục;Năm xuất bản;Số trang;Mã bản sao\r\n" +
                       "\"Sách hợp lệ\";\"Tác giả A\";9786049990001;\"Công nghệ thông tin\";2023;300;\"9786049990001-C01\"\r\n" +
                       "\"Sách năm sai\";\"Tác giả C\";9786049990002;\"Công nghệ thông tin\";1800;300;\"Y-C01\"\r\n");
        var result = await import.CommitAsync(csv2, ".csv", "test.csv", "CreateOnly", false, 99, default);
        Assert.Equal(1, result.CreatedTitles);
        Assert.Equal(1, result.CreatedCopies);
        Assert.Equal(1, result.SkippedRows);
        Assert.True(await db.Books.AnyAsync(b => b.Isbn == "9786049990001"));
        Assert.False(await db.Books.AnyAsync(b => b.Isbn == "9786049990002"));
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "BookImport"));
    }

    [Fact] public async Task Reports_ReconcileWithSeededData()
    {
        var (db, _, _, reports, _) = await NewAsync();
        var cat = await db.Categories.FirstAsync();
        var book = new Book { Title = "Báo cáo sách", Author = "A", Isbn = "9786048880001", CategoryId = cat.Id, IsActive = true };
        db.Books.Add(book); await db.SaveChangesAsync();
        db.BookCopies.Add(new BookCopy { BookId = book.Id, CopyCode = "R-C01", Status = CopyStatuses.Available });
        db.BookCopies.Add(new BookCopy { BookId = book.Id, CopyCode = "R-C02", Status = CopyStatuses.Lost });
        var student = new User { Username = "sv1", FullName = "Sinh viên 1", Email = "sv1@test.local", Role = Roles.Student, IsActive = true, CardExpiresAt = DateTime.UtcNow.AddYears(2) };
        db.Users.Add(student); await db.SaveChangesAsync();
        var loan = new Loan { LoanCode = "PMREP1", StudentId = student.Id, BookId = book.Id, Status = LoanStatuses.Returned, RegistrationDate = DateTime.UtcNow.AddDays(-2), ReturnDate = DateTime.UtcNow.AddDays(-1), BorrowDate = DateTime.UtcNow.AddDays(-5), DueDate = DateTime.UtcNow.AddDays(-3) };
        db.Loans.Add(loan); await db.SaveChangesAsync();
        db.Fines.Add(new Fine { LoanId = loan.Id, StudentId = student.Id, ChargeType = FineChargeTypes.Overdue, OverdueDays = 2, DailyRate = 5000, Amount = 10000, Status = FineStatuses.Unpaid, CreatedAt = DateTime.UtcNow });
        db.Fines.Add(new Fine { LoanId = loan.Id, StudentId = student.Id, ChargeType = FineChargeTypes.LostBook, OverdueDays = 0, DailyRate = 0, Amount = 80000, Status = FineStatuses.Unpaid, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var inv = await reports.InventoryAsync(null, default);
        Assert.Equal(1, inv.TotalTitles); Assert.Equal(2, inv.TotalCopies);
        Assert.Equal(1, inv.Available); Assert.Equal(1, inv.Lost);
        var fines = await reports.FinesAsync(null, null, default);
        Assert.Equal(2, fines.UnpaidCount); Assert.Equal(90000, fines.UnpaidAmount);
        Assert.Equal(1, fines.LostCount); Assert.Equal(80000, fines.LostAmount);
        var months = await reports.LoansByMonthAsync(null, null, default);
        Assert.Contains(months, m => m.Registrations == 1 && m.Returns == 1 && m.OverdueReturns == 1);
    }

    [Fact] public async Task LostReturn_CreatesCompensationFineAndClosesLoan()
    {
        var (db, loans, import, _, _) = await NewAsync();
        var cat = await db.Categories.FirstAsync();
        var book = new Book { Title = "Sách mất", Author = "A", Isbn = "9786047770001", CategoryId = cat.Id, IsActive = true, ReplacementPrice = 120000 };
        db.Books.Add(book); await db.SaveChangesAsync();
        var copy = new BookCopy { BookId = book.Id, CopyCode = "L-C01", Status = CopyStatuses.Borrowed };
        db.BookCopies.Add(copy);
        var student = new User { Username = "svlost", FullName = "SV Mất", Email = "lost@test.local", Role = Roles.Student, IsActive = true, CardExpiresAt = DateTime.UtcNow.AddYears(2) };
        db.Users.Add(student); await db.SaveChangesAsync();
        var loan = new Loan { LoanCode = "PMLOST1", StudentId = student.Id, BookId = book.Id, BookCopyId = copy.Id, Status = LoanStatuses.Borrowed, BorrowDate = DateTime.UtcNow.AddDays(-3), DueDate = DateTime.UtcNow.AddDays(11) };
        db.Loans.Add(loan); await db.SaveChangesAsync();
        // Reservation waiting must NOT receive the lost copy
        var other = new User { Username = "svother", FullName = "SV Chờ", Email = "other@test.local", Role = Roles.Student, IsActive = true, CardExpiresAt = DateTime.UtcNow.AddYears(2) };
        db.Users.Add(other); await db.SaveChangesAsync();
        db.Reservations.Add(new Reservation { StudentId = other.Id, BookId = book.Id, Status = ReservationStatuses.Waiting, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var ctrl = new LoansController(db, loans);
        SetUser(ctrl, 99, Roles.Librarian);
        var res = await ctrl.Return(new ReturnLoanRequest("PMLOST1", null, "Mất sách", null, "Lost", null), default);
        Assert.IsType<OkObjectResult>(res);
        var updated = await db.Loans.FirstAsync(l => l.Id == loan.Id);
        Assert.Equal(LoanStatuses.Lost, updated.Status);
        Assert.Equal(CopyStatuses.Lost, (await db.BookCopies.FindAsync(copy.Id))!.Status);
        var fine = await db.Fines.FirstAsync(f => f.LoanId == loan.Id && f.ChargeType == FineChargeTypes.LostBook);
        Assert.Equal(120000, fine.Amount);
        var reservation = await db.Reservations.FirstAsync(r => r.StudentId == other.Id);
        Assert.Equal(ReservationStatuses.Waiting, reservation.Status);
    }

    [Fact] public async Task LoanRuleUpdate_ValidationAndFutureOnlyAudit()
    {
        var (db, loans, _, _, _) = await NewAsync();
        var admin = new AdminController(db, loans, new DemoService(db, loans), new DevEnv());
        SetUser(admin, 1, Roles.Admin);
        var bad = await admin.UpdateRule(new LoanRuleUpdateRequest(0, 14, 7, 1, 48, 5000, true, true), default);
        Assert.IsType<ObjectResult>(bad); Assert.Equal(400, ((ObjectResult)bad).StatusCode);
        var ok = await admin.UpdateRule(new LoanRuleUpdateRequest(3, 10, 5, 1, 24, 7000, true, true), default);
        var okResult = Assert.IsType<OkObjectResult>(ok);
        var dto = Assert.IsType<LoanRuleDto>(okResult.Value);
        Assert.Equal(3, dto.MaxBooks); Assert.Equal(7000, dto.DailyFine);
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "LoanRuleUpdated" && (a.Summary ?? "").Contains("MaxBooks=5") && (a.Summary ?? "").Contains("MaxBooks=3")));
    }

    [Fact] public async Task AuditViewer_SupportsFilteringAndIsStaffOnly()
    {
        var (db, _, _, _, _) = await NewAsync();
        db.AuditLogs.Add(new AuditLog { ActorUserId = 0, Action = "BookLost", EntityType = "Loan", EntityId = 5, Summary = "Báo mất PM1" });
        db.AuditLogs.Add(new AuditLog { ActorUserId = 0, Action = "BookImport", EntityType = "Book", Summary = "Import file.xlsx" });
        await db.SaveChangesAsync();
        var ctrl = new AuditLogsController(db);
        var res = await ctrl.List(null, "BookLost", null, null, null, null, 1, 20, default);
        var paged = Assert.IsType<OkObjectResult>(res).Value as PagedResult<AuditLogDto>;
        Assert.NotNull(paged); Assert.Equal(1, paged!.TotalCount); Assert.Equal("BookLost", paged.Items[0].Action);
        var attr = Assert.Single(typeof(AuditLogsController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), false) as Microsoft.AspNetCore.Authorization.AuthorizeAttribute[]);
        Assert.Contains("Librarian", attr.Roles); Assert.Contains("Admin", attr.Roles);
    }

    [Fact] public async Task DemoCleanup_RemovesOnlySmokeMarkedRecords()
    {
        var (db, _, _, _, demo) = await NewAsync();
        var cat = await db.Categories.FirstAsync();
        var smokeBook = new Book { Title = "P3 Smoke Book xyz", Author = "A", Isbn = "9786046660001", CategoryId = cat.Id, IsActive = true };
        var keepBook = new Book { Title = "Sách thật giữ lại", Author = "A", Isbn = "9786046660002", CategoryId = cat.Id, IsActive = true };
        db.Books.AddRange(smokeBook, keepBook); await db.SaveChangesAsync();
        db.BookCopies.Add(new BookCopy { BookId = smokeBook.Id, CopyCode = "SMOKE-C01", Status = CopyStatuses.Available });
        var smokeUser = new User { Username = "p3smoke1", FullName = "P3 Smoke User", Email = "smoke@test.local", Role = Roles.Student, IsActive = true };
        db.Users.Add(smokeUser); await db.SaveChangesAsync();
        var result = await demo.CleanupSmokeAsync(1, default);
        Assert.Equal(1, result.RemovedBooks); Assert.Equal(1, result.RemovedUsers);
        Assert.True(await db.Books.AnyAsync(b => b.Id == keepBook.Id));
        Assert.False(await db.Books.AnyAsync(b => b.Title.Contains("P3 Smoke")));
        Assert.False(await db.Users.AnyAsync(u => u.Username == "p3smoke1"));
    }

    [Fact] public async Task DemoResetGuard_RequiresAdminConfirmationPhraseInController()
    {
        var (db, loans, _, _, demo) = await NewAsync();
        var admin = new AdminController(db, loans, demo, new DevEnv());
        SetUser(admin, 1, Roles.Admin);
        var bad = await admin.CleanupSmoke(new DemoCleanupRequest("WRONG"), default);
        Assert.IsType<ObjectResult>(bad); Assert.Equal(400, ((ObjectResult)bad).StatusCode);
        var badReset = await admin.ResetDemo(new DemoResetRequest("CLEAN_SMOKE_DATA"), default);
        Assert.IsType<ObjectResult>(badReset);
    }
}
