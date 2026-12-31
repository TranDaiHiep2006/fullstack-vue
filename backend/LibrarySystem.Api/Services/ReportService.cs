using ClosedXML.Excel;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Services;

/// <summary>Báo cáo thật từ DB (P4). Mọi tổng đều khớp danh sách/dashboard với cùng bộ lọc.</summary>
public class ReportService(AppDbContext db)
{
    private static (DateTime From, DateTime To) Range(DateTime? from, DateTime? to)
    {
        var f = from ?? new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var t = to ?? DateTime.UtcNow;
        if (t < f) (f, t) = (t, f);
        return (f, t.AddDays(1).AddTicks(-1));
    }

    public async Task<List<LoansByMonthDto>> LoansByMonthAsync(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var (f, t) = Range(from, to);
        var loans = await db.Loans.Where(l => l.RegistrationDate >= f && l.RegistrationDate <= t).ToListAsync(ct);
        var months = new Dictionary<string, LoansByMonthDto>();
        LoansByMonthDto G(DateTime d)
        {
            var k = d.ToString("yyyy-MM");
            if (!months.TryGetValue(k, out var v)) { v = new LoansByMonthDto(k, 0, 0, 0, 0, 0); months[k] = v; }
            return v;
        }
        foreach (var l in loans)
        {
            var m = G(l.RegistrationDate);
            months[m.Month] = m with { Registrations = m.Registrations + 1 };
            if (l.ApprovedDate != null) { var a = G(l.ApprovedDate.Value); months[a.Month] = a with { Approvals = a.Approvals + 1 }; }
            if (l.BorrowDate != null) { var b = G(l.BorrowDate.Value); months[b.Month] = b with { Pickups = b.Pickups + 1 }; }
            if (l.ReturnDate != null)
            {
                var r = G(l.ReturnDate.Value); months[r.Month] = r with { Returns = r.Returns + 1 };
                // Trả quá hạn: có phạt Overdue gắn phiếu này (ngày trả theo ReturnDate).
                bool overdueRet = await db.Fines.AnyAsync(x => x.LoanId == l.Id && (x.ChargeType == FineChargeTypes.Overdue || x.ChargeType == "" || x.ChargeType == null) && x.OverdueDays > 0, ct);
                if (overdueRet) { var r2 = G(l.ReturnDate.Value); months[r2.Month] = r2 with { OverdueReturns = r2.OverdueReturns + 1 }; }
            }
        }
        return months.Values.OrderBy(x => x.Month).ToList();
    }

    public async Task<List<OverdueReportRowDto>> OverdueAsync(decimal dailyFineFallback, CancellationToken ct)
    {
        var today = LoanService.VnToday();
        var loans = await db.Loans.Include(l => l.Student).Include(l => l.Book).Include(l => l.BookCopy)
            .Where(l => l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue).ToListAsync(ct);
        return loans.Where(l => LoanService.IsOverdueLoan(l, today))
            .Select(l =>
            {
                int days = LoanService.OverdueDaysCalc(l.DueDate, DateTime.UtcNow);
                return new OverdueReportRowDto(l.Id, l.LoanCode, l.StudentId, l.Student?.FullName ?? "", l.Student?.Username ?? "",
                    l.Book?.Title ?? l.BookCopy?.Book?.Title ?? "", l.BookCopy?.CopyCode, l.DueDate, days, days * dailyFineFallback);
            }).OrderByDescending(x => x.OverdueDays).ToList();
    }

    public async Task<FineSummaryDto> FinesAsync(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var (f, t) = Range(from, to);
        var fines = await db.Fines.Where(x => x.CreatedAt >= f && x.CreatedAt <= t).ToListAsync(ct);
        var byMonth = fines.GroupBy(x => new { M = x.CreatedAt.ToString("yyyy-MM"), x.Status, x.ChargeType })
            .Select(g => new FineMonthRowDto(g.Key.M, g.Key.Status, string.IsNullOrWhiteSpace(g.Key.ChargeType) ? FineChargeTypes.Overdue : g.Key.ChargeType, g.Count(), g.Sum(x => x.Amount)))
            .OrderBy(x => x.Month).ToList();
        (int, decimal) Sum(string st, string? ctType = null)
        {
            var q = fines.Where(x => x.Status == st && (ctType == null || x.ChargeType == ctType));
            return (q.Count(), q.Sum(x => x.Amount));
        }
        var (uc, ua) = Sum(FineStatuses.Unpaid); var (pc, pa) = Sum(FineStatuses.Paid); var (wc, wa) = Sum(FineStatuses.Waived);
        var (lc, la) = Sum(FineStatuses.Unpaid, FineChargeTypes.LostBook);
        var (dc, da) = Sum(FineStatuses.Unpaid, FineChargeTypes.DamagedBook);
        return new FineSummaryDto(byMonth, uc, ua, pc, pa, wc, wa, lc, la, dc, da);
    }

    public async Task<InventorySummaryDto> InventoryAsync(int? categoryId, CancellationToken ct)
    {
        var books = await db.Books.Include(b => b.Category).Include(b => b.Copies)
            .Where(b => b.IsActive && (categoryId == null || b.CategoryId == categoryId.Value)).ToListAsync(ct);
        var rows = books.GroupBy(b => new { b.CategoryId, Name = b.Category != null ? b.Category.Name : "" })
            .Select(g => new InventoryCategoryRowDto(g.Key.CategoryId, g.Key.Name, g.Count(),
                g.Sum(b => b.Copies.Count),
                g.Sum(b => b.Copies.Count(c => c.Status == CopyStatuses.Available)),
                g.Sum(b => b.Copies.Count(c => c.Status == CopyStatuses.Borrowed)),
                g.Sum(b => b.Copies.Count(c => c.Status == CopyStatuses.Reserved)),
                g.Sum(b => b.Copies.Count(c => c.Status == CopyStatuses.Repair)),
                g.Sum(b => b.Copies.Count(c => c.Status == CopyStatuses.Lost)),
                g.Sum(b => b.Copies.Count(c => c.Status == CopyStatuses.Damaged)),
                g.Sum(b => b.Copies.Count(c => c.Status == CopyStatuses.Withdrawn))))
            .OrderBy(x => x.CategoryName).ToList();
        return new InventorySummaryDto(rows, rows.Sum(x => x.Titles), rows.Sum(x => x.TotalCopies),
            rows.Sum(x => x.Available), rows.Sum(x => x.Borrowed), rows.Sum(x => x.Reserved),
            rows.Sum(x => x.Repair), rows.Sum(x => x.Lost), rows.Sum(x => x.Damaged), rows.Sum(x => x.Withdrawn));
    }

    public async Task<List<TopBookRowDto>> TopBooksAsync(DateTime? from, DateTime? to, int take, CancellationToken ct)
    {
        var (f, t) = Range(from, to);
        var loans = await db.Loans.Include(l => l.Book).ThenInclude(b => b!.Category).Include(l => l.BookCopy).ThenInclude(c => c!.Book).ThenInclude(b => b!.Category)
            .Where(l => l.RegistrationDate >= f && l.RegistrationDate <= t && l.BorrowDate != null).ToListAsync(ct);
        return loans.GroupBy(l => l.BookId ?? l.BookCopy?.BookId ?? 0)
            .Where(g => g.Key != 0)
            .Select(g => new TopBookRowDto(g.Key, g.First().Book?.Title ?? g.First().BookCopy?.Book?.Title ?? "", g.First().Book?.Author ?? "", g.First().Book?.Category?.Name, g.Count()))
            .OrderByDescending(x => x.BorrowCount).Take(Math.Clamp(take, 1, 50)).ToList();
    }

    public async Task<List<TopReaderRowDto>> TopReadersAsync(DateTime? from, DateTime? to, int take, CancellationToken ct)
    {
        var (f, t) = Range(from, to);
        var loans = await db.Loans.Include(l => l.Student)
            .Where(l => l.RegistrationDate >= f && l.RegistrationDate <= t).ToListAsync(ct);
        var today = LoanService.VnToday();
        var result = new List<TopReaderRowDto>();
        foreach (var g in loans.GroupBy(l => l.StudentId))
        {
            var s = g.First().Student;
            int overdue = g.Count(l => LoanService.IsOverdueLoan(l, today));
            decimal unpaid = await db.Fines.Where(x => x.StudentId == g.Key && x.Status == FineStatuses.Unpaid).SumAsync(x => x.Amount, ct);
            result.Add(new TopReaderRowDto(g.Key, s?.FullName ?? "", s?.Username ?? "", s?.ClassCode, g.Count(), overdue, unpaid));
        }
        return result.OrderByDescending(x => x.LoanCount).Take(Math.Clamp(take, 1, 50)).ToList();
    }

    public async Task<ReservationReportDto> ReservationsAsync(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var (f, t) = Range(from, to);
        int C(string st) => db.Reservations.Count(r => r.Status == st);
        var fulfilled = await db.Reservations.Where(r => r.Status == ReservationStatuses.Fulfilled && r.FulfilledAt != null && r.FulfilledAt >= f && r.FulfilledAt <= t).ToListAsync(ct);
        double avg = fulfilled.Count == 0 ? 0 : fulfilled.Average(r => (r.FulfilledAt!.Value - r.CreatedAt).TotalHours);
        return new ReservationReportDto(C(ReservationStatuses.Waiting), C(ReservationStatuses.ReadyForPickup),
            C(ReservationStatuses.Fulfilled), C(ReservationStatuses.Cancelled), C(ReservationStatuses.Expired), Math.Round(avg, 1), fulfilled.Count);
    }

    // ---------- Export ----------
    public static byte[] ToExcel(string sheet, string[] headers, IEnumerable<string[]> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheet);
        for (int i = 0; i < headers.Length; i++) { var c = ws.Cell(1, i + 1); c.Value = headers[i]; c.Style.Font.Bold = true; }
        int r = 2;
        foreach (var row in rows) { for (int i = 0; i < headers.Length; i++) ws.Cell(r, i + 1).Value = i < row.Length ? row[i] : ""; r++; }
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream(); wb.SaveAs(ms); return ms.ToArray();
    }

    public static byte[] ToCsv(string[] headers, IEnumerable<string[]> rows)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("﻿" + string.Join(";", headers.Select(Q)) + "\r\n");
        foreach (var row in rows) sb.Append(string.Join(";", row.Select(Q)) + "\r\n");
        return System.Text.Encoding.UTF8.GetBytes(sb.ToString());
    }

    private static string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
    public static string Money(decimal v) => v.ToString("N0");
    public static string D(DateTime? v) => v?.ToString("dd/MM/yyyy") ?? "";
}
