using System.Security.Claims;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using LibrarySystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Controllers;

[ApiController]
[Route("api/import")]
[Authorize(Roles = "Librarian,Admin")]
public class ImportController(ImportService importService) : ControllerBase
{
    private static IActionResult Err(ControllerBase c, string code, string message, int status = 400)
        => c.StatusCode(status, new ErrorResponse(code, message));
    private int CurrentId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("template")]
    public IActionResult Template() => File(ImportService.BuildTemplate(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "mau-import-sach.xlsx");

    private (string? error, string ext, string mode, bool createCategory) ValidateUpload(IFormFile? file, string? mode)
    {
        if (file == null || file.Length == 0) return ("Hãy chọn file để nhập.", "", "", false);
        if (file.Length > ImportService.MaxFileBytes) return ("File vượt quá giới hạn 5MB.", "", "", false);
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".xlsx" or ".csv")) return ("Chỉ hỗ trợ file .xlsx hoặc .csv.", "", "", false);
        var m = string.IsNullOrWhiteSpace(mode) ? "CreateOnly" : mode.Trim();
        if (!ImportService.Modes.Contains(m)) return ("Chế độ nhập không hợp lệ.", "", "", false);
        return (null, ext, m, false);
    }

    [HttpPost("preview")]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<IActionResult> Preview(CancellationToken ct, [FromForm] IFormFile? file, [FromForm] string? mode, [FromForm] bool createCategory = false)
    {
        var (error, ext, m, _) = ValidateUpload(file, mode);
        if (error != null) return Err(this, "VALIDATION_ERROR", error);
        try
        {
            await using var s = file!.OpenReadStream();
            var dto = await importService.PreviewAsync(s, ext, file.FileName, m, createCategory, ct);
            return Ok(dto);
        }
        catch (Exception) { return Err(this, "INVALID_FILE", "Không đọc được file. Hãy kiểm tra đúng định dạng .xlsx/.csv và cấu trúc cột như file mẫu."); }
    }

    [HttpPost("commit")]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<IActionResult> Commit(CancellationToken ct, [FromForm] IFormFile? file, [FromForm] string? mode, [FromForm] bool createCategory = false)
    {
        var (error, ext, m, _) = ValidateUpload(file, mode);
        if (error != null) return Err(this, "VALIDATION_ERROR", error);
        try
        {
            await using var s = file!.OpenReadStream();
            var dto = await importService.CommitAsync(s, ext, file.FileName, m, createCategory, CurrentId(), ct);
            return Ok(dto);
        }
        catch (Exception) { return Err(this, "INVALID_FILE", "Không nhập được file. Hãy kiểm tra lại định dạng và thử xem trước trước khi nhập."); }
    }

    [HttpGet("errors.csv")]
    public IActionResult ErrorsCsv() => BadRequest(new ErrorResponse("VALIDATION_ERROR", "Hãy nhập dữ liệu trước để tạo báo cáo lỗi."));
}

[ApiController]
[Route("api/reports")]
[Authorize(Roles = "Librarian,Admin")]
public class ReportsController(ReportService reports, LoanService loans, AppDbContext db) : ControllerBase
{
    private int CurrentId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private async Task<IActionResult> AuditExport(string what, CancellationToken ct)
    {
        LoanService.AddAudit(db, CurrentId(), "ReportExport", "Report", null, $"Xuất báo cáo: {what}.");
        await db.SaveChangesAsync(ct);
        return Ok();
    }
    private IActionResult FileResult(byte[] bytes, string name, string format)
        => format?.Equals("csv", StringComparison.OrdinalIgnoreCase) == true
            ? File(bytes, "text/csv; charset=utf-8", name.Replace(".xlsx", ".csv"))
            : File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);

    [HttpGet("loans-by-month")]
    public async Task<IActionResult> LoansByMonth([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
        => Ok(await reports.LoansByMonthAsync(from, to, ct));

    [HttpGet("overdue")]
    public async Task<IActionResult> OverdueDownload([FromQuery] string? format, CancellationToken ct)
    {
        var rule = await loans.GetRuleAsync(ct);
        var rows = await reports.OverdueAsync(rule.DailyFine, ct);
        if (string.IsNullOrWhiteSpace(format)) return Ok(rows);
        await AuditExport("overdue", ct);
        var headers = new[] { "Mã phiếu", "Sinh viên", "Mã SV", "Đầu sách", "Mã bản sao", "Hạn trả", "Số ngày quá hạn", "Phạt dự kiến (VNĐ)" };
        var data = rows.Select(r => new[] { r.LoanCode, r.StudentName, r.StudentCode, r.BookTitle, r.CopyCode ?? "", ReportService.D(r.DueDate), r.OverdueDays.ToString(), ReportService.Money(r.EstimatedFine) });
        return FileResult(format == "csv" ? ReportService.ToCsv(headers, data) : ReportService.ToExcel("Qua han", headers, data), "bao-cao-qua-han.xlsx", format);
    }

    [HttpGet("fines")]
    public async Task<IActionResult> Fines([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
        => Ok(await reports.FinesAsync(from, to, ct));

    [HttpGet("fines/export")]
    public async Task<IActionResult> FinesExport([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? format, CancellationToken ct)
    {
        var s = await reports.FinesAsync(from, to, ct);
        await AuditExport("fines", ct);
        var headers = new[] { "Tháng", "Trạng thái", "Loại khoản", "Số khoản", "Số tiền (VNĐ)" };
        var data = s.ByMonth.Select(r => new[] { r.Month, r.Status, r.ChargeType, r.Count.ToString(), ReportService.Money(r.Amount) });
        return FileResult(format == "csv" ? ReportService.ToCsv(headers, data) : ReportService.ToExcel("Bao cao phat", headers, data), "bao-cao-phat.xlsx", format ?? "xlsx");
    }

    [HttpGet("inventory")]
    public async Task<IActionResult> Inventory([FromQuery] int? categoryId, CancellationToken ct)
        => Ok(await reports.InventoryAsync(categoryId, ct));

    [HttpGet("inventory/export")]
    public async Task<IActionResult> InventoryExport([FromQuery] int? categoryId, [FromQuery] string? format, CancellationToken ct)
    {
        var s = await reports.InventoryAsync(categoryId, ct);
        await AuditExport("inventory", ct);
        var headers = new[] { "Danh mục", "Đầu sách", "Tổng bản sao", "Còn trên kệ", "Đang mượn", "Đã đặt trước", "Cần sửa", "Đã mất", "Hư hỏng", "Ngừng lưu hành" };
        var data = s.ByCategory.Select(r => new[] { r.CategoryName, r.Titles.ToString(), r.TotalCopies.ToString(), r.Available.ToString(), r.Borrowed.ToString(), r.Reserved.ToString(), r.Repair.ToString(), r.Lost.ToString(), r.Damaged.ToString(), r.Withdrawn.ToString() });
        return FileResult(format == "csv" ? ReportService.ToCsv(headers, data) : ReportService.ToExcel("Ton kho", headers, data), "bao-cao-ton-kho.xlsx", format ?? "xlsx");
    }

    [HttpGet("loans/export")]
    public async Task<IActionResult> LoansExport([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? format, CancellationToken ct)
    {
        var s = await reports.LoansByMonthAsync(from, to, ct);
        await AuditExport("loans-by-month", ct);
        var headers = new[] { "Tháng", "Đăng ký", "Duyệt", "Lấy sách", "Trả sách", "Trả quá hạn" };
        var data = s.Select(r => new[] { r.Month, r.Registrations.ToString(), r.Approvals.ToString(), r.Pickups.ToString(), r.Returns.ToString(), r.OverdueReturns.ToString() });
        return FileResult(format == "csv" ? ReportService.ToCsv(headers, data) : ReportService.ToExcel("Muon theo thang", headers, data), "bao-cao-muon-theo-thang.xlsx", format ?? "xlsx");
    }

    [HttpGet("top-books")]
    public async Task<IActionResult> TopBooks(CancellationToken ct, [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int take = 10)
        => Ok(await reports.TopBooksAsync(from, to, take, ct));

    [HttpGet("top-readers")]
    public async Task<IActionResult> TopReaders(CancellationToken ct, [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int take = 10)
        => Ok(await reports.TopReadersAsync(from, to, take, ct));

    [HttpGet("reservations")]
    public async Task<IActionResult> Reservations([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
        => Ok(await reports.ReservationsAsync(from, to, ct));
}

[ApiController]
[Route("api/audit-logs")]
[Authorize(Roles = "Librarian,Admin")]
public class AuditLogsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? actorId, [FromQuery] string? action, [FromQuery] string? entityType, [FromQuery] string? keyword,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var q = db.AuditLogs.AsQueryable();
        // Actor tên lấy từ Users (ActorUserId=0 là hệ thống).
        var users = await db.Users.Select(u => new { u.Id, u.FullName, u.Username }).ToListAsync(ct);
        string ActorName(int id) => id == 0 ? "Hệ thống" : users.FirstOrDefault(u => u.Id == id) is { } u ? $"{u.FullName} ({u.Username})" : $"#{id}";
        if (actorId.HasValue) q = q.Where(a => a.ActorUserId == actorId.Value);
        if (!string.IsNullOrWhiteSpace(action)) q = q.Where(a => a.Action.Contains(action.Trim()));
        if (!string.IsNullOrWhiteSpace(entityType)) q = q.Where(a => a.EntityType == entityType.Trim());
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim().ToLower();
            q = q.Where(a => (a.Summary != null && a.Summary.ToLower().Contains(k)) || a.Action.ToLower().Contains(k));
        }
        if (from.HasValue) q = q.Where(a => a.CreatedAt >= from.Value);
        if (to.HasValue) q = q.Where(a => a.CreatedAt <= to.Value.AddDays(1).AddTicks(-1));
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<AuditLogDto>(items.Select(a => new AuditLogDto(a.Id, a.ActorUserId, ActorName(a.ActorUserId), a.Action, a.EntityType, a.EntityId, a.Summary, a.CreatedAt)).ToList(), total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] string? format, CancellationToken ct)
    {
        var users = await db.Users.Select(u => new { u.Id, u.FullName, u.Username }).ToListAsync(ct);
        var items = await db.AuditLogs.OrderByDescending(a => a.CreatedAt).Take(5000).ToListAsync(ct);
        var headers = new[] { "Thời gian", "Người thực hiện", "Hành động", "Đối tượng", "Mã đối tượng", "Nội dung" };
        var data = items.Select(a => new[] { a.CreatedAt.ToString("dd/MM/yyyy HH:mm"), a.ActorUserId == 0 ? "Hệ thống" : users.FirstOrDefault(u => u.Id == a.ActorUserId)?.FullName ?? "", a.Action, a.EntityType, a.EntityId?.ToString() ?? "", a.Summary ?? "" });
        var bytes = format == "csv" ? ReportService.ToCsv(headers, data) : ReportService.ToExcel("Nhat ky kiem toan", headers, data);
        return File(bytes, format == "csv" ? "text/csv; charset=utf-8" : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", format == "csv" ? "nhat-ky-kiem-toan.csv" : "nhat-ky-kiem-toan.xlsx");
    }
}

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController(AppDbContext db, LoanService loans, DemoService demo, Microsoft.AspNetCore.Hosting.IWebHostEnvironment env) : ControllerBase
{
    private int CurrentId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static IActionResult Err(ControllerBase c, string code, string message, int status = 400)
        => c.StatusCode(status, new ErrorResponse(code, message));

    [HttpGet("loan-rule")]
    public async Task<IActionResult> GetRule(CancellationToken ct)
    {
        var r = await loans.GetRuleAsync(ct);
        return Ok(new LoanRuleDto(r.MaxBooks, r.LoanDays, r.RenewalDays, r.MaxRenewals, r.PickupWindowHours, r.DailyFine, r.BlockOnOverdue, r.BlockOnUnpaidFine));
    }

    [HttpPut("loan-rule")]
    public async Task<IActionResult> UpdateRule(LoanRuleUpdateRequest req, CancellationToken ct)
    {
        var errors = new List<string>();
        if (req.MaxBooks < 1 || req.MaxBooks > 50) errors.Add("Số cuốn tối đa phải từ 1 đến 50.");
        if (req.LoanDays < 1 || req.LoanDays > 365) errors.Add("Hạn mượn phải từ 1 đến 365 ngày.");
        if (req.RenewalDays < 0 || req.RenewalDays > 365) errors.Add("Ngày gia hạn thêm phải từ 0 đến 365.");
        if (req.MaxRenewals < 0 || req.MaxRenewals > 10) errors.Add("Số lần gia hạn tối đa phải từ 0 đến 10.");
        if (req.PickupWindowHours < 1 || req.PickupWindowHours > 720) errors.Add("Cửa sổ lấy sách phải từ 1 đến 720 giờ.");
        if (req.DailyFine < 0 || req.DailyFine > 1000000) errors.Add("Đơn giá phạt phải từ 0 đến 1.000.000đ.");
        if (errors.Count > 0) return Err(this, "VALIDATION_ERROR", string.Join(" ", errors));
        var rule = await db.LoanRules.FirstOrDefaultAsync(ct);
        if (rule == null)
        {
            rule = new LoanRule();
            db.LoanRules.Add(rule);
            await db.SaveChangesAsync(ct);
        }
        var old = $"MaxBooks={rule.MaxBooks},LoanDays={rule.LoanDays},RenewalDays={rule.RenewalDays},MaxRenewals={rule.MaxRenewals},PickupWindowHours={rule.PickupWindowHours},DailyFine={rule.DailyFine:N0},BlockOnOverdue={rule.BlockOnOverdue},BlockOnUnpaidFine={rule.BlockOnUnpaidFine}";
        rule.MaxBooks = req.MaxBooks; rule.LoanDays = req.LoanDays; rule.RenewalDays = req.RenewalDays; rule.MaxRenewals = req.MaxRenewals;
        rule.PickupWindowHours = req.PickupWindowHours; rule.DailyFine = req.DailyFine; rule.BlockOnOverdue = req.BlockOnOverdue; rule.BlockOnUnpaidFine = req.BlockOnUnpaidFine;
        var nw = $"MaxBooks={req.MaxBooks},LoanDays={req.LoanDays},RenewalDays={req.RenewalDays},MaxRenewals={req.MaxRenewals},PickupWindowHours={req.PickupWindowHours},DailyFine={req.DailyFine:N0},BlockOnOverdue={req.BlockOnOverdue},BlockOnUnpaidFine={req.BlockOnUnpaidFine}";
        LoanService.AddAudit(db, CurrentId(), "LoanRuleUpdated", "LoanRule", rule.Id, $"Đổi quy tắc mượn. Cũ: {old}. Mới: {nw}. Chỉ áp dụng cho đăng ký/duyệt/lấy/gia hạn/phạt mới; phiếu & phạt cũ giữ nguyên hạn và đơn giá đã lưu.");
        await db.SaveChangesAsync(ct);
        return Ok(new LoanRuleDto(rule.MaxBooks, rule.LoanDays, rule.RenewalDays, rule.MaxRenewals, rule.PickupWindowHours, rule.DailyFine, rule.BlockOnOverdue, rule.BlockOnUnpaidFine));
    }

    [HttpGet("demo/snapshot")]
    public async Task<IActionResult> Snapshot(CancellationToken ct) => Ok(await demo.SnapshotAsync(ct));

    [HttpPost("demo/cleanup-smoke")]
    public async Task<IActionResult> CleanupSmoke(DemoCleanupRequest req, CancellationToken ct)
    {
        if (!env.IsDevelopment()) return Err(this, "FORBIDDEN", "Dọn dữ liệu demo chỉ bật ở môi trường Development.", 403);
        if (req.Confirmation != DemoService.CleanupConfirmationPhrase) return Err(this, "CONFIRMATION_REQUIRED", $"Vui lòng nhập đúng mã xác nhận {DemoService.CleanupConfirmationPhrase}.");
        return Ok(await demo.CleanupSmokeAsync(CurrentId(), ct));
    }

    [HttpPost("demo/reset")]
    public async Task<IActionResult> ResetDemo(DemoResetRequest req, CancellationToken ct)
    {
        if (!env.IsDevelopment()) return Err(this, "FORBIDDEN", "Đặt lại dữ liệu demo chỉ bật ở môi trường Development.", 403);
        if (req.Confirmation != DemoService.ResetConfirmationPhrase) return Err(this, "CONFIRMATION_REQUIRED", $"Vui lòng nhập đúng mã xác nhận {DemoService.ResetConfirmationPhrase}.");
        // Xóa toàn bộ dữ liệu nghiệp vụ/kho rồi seed lại từ đầu (chỉ Development + Admin + xác nhận tường minh).
        var fines = await db.Fines.ToListAsync(ct); db.Fines.RemoveRange(fines);
        var notifs = await db.Notifications.ToListAsync(ct); db.Notifications.RemoveRange(notifs);
        var res = await db.Reservations.ToListAsync(ct); db.Reservations.RemoveRange(res);
        var loanList = await db.Loans.ToListAsync(ct); db.Loans.RemoveRange(loanList);
        var copies = await db.BookCopies.ToListAsync(ct); db.BookCopies.RemoveRange(copies);
        var books = await db.Books.ToListAsync(ct); db.Books.RemoveRange(books);
        var users = await db.Users.ToListAsync(ct); db.Users.RemoveRange(users);
        var cats = await db.Categories.ToListAsync(ct); db.Categories.RemoveRange(cats);
        await db.SaveChangesAsync(ct);
        await SeedData.SeedAsync(db, ct);
        LoanService.AddAudit(db, CurrentId(), "DemoReset", "System", null, "Đặt lại toàn bộ dữ liệu demo (Development, Admin xác nhận).");
        await db.SaveChangesAsync(ct);
        return Ok(new DemoResetResultDto(await demo.SnapshotAsync(ct)));
    }
}
