using System.Security.Claims;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using LibrarySystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Controllers;

/// <summary>Phạt quá hạn: sinh viên xem của mình; thủ thư ghi nhận đóng; Admin miễn phạt.</summary>
[ApiController]
[Route("api/fines")]
[Authorize]
public class FinesController(AppDbContext db) : ControllerBase
{
    private int CurrentId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static IActionResult Err(ControllerBase c, string code, string message, int status = 400)
        => c.StatusCode(status, new ErrorResponse(code, message));

    private static FineDto ToDto(Fine f)
    {
        var loan = f.Loan;
        var copy = loan?.BookCopy;
        var book = loan?.Book ?? copy?.Book;
        var student = f.Student ?? loan?.Student;
        return new FineDto(
            f.Id, f.LoanId, loan?.LoanCode ?? "", f.StudentId,
            student?.FullName ?? "", student?.Username ?? "",
            book?.Title ?? "(Không rõ đầu sách)", copy?.CopyCode,
            f.OverdueDays, f.DailyRate, f.Amount, f.Reason, f.Status, f.CreatedAt,
            loan?.DueDate, loan?.ReturnDate,
            f.PaidDate, f.PaymentMethod, f.CollectedById, f.WaivedById, f.Note, (string.IsNullOrWhiteSpace(f.ChargeType) ? FineChargeTypes.Overdue : f.ChargeType));
    }

    private IQueryable<Fine> Query() => db.Fines
        .Include(f => f.Student).Include(f => f.Loan).ThenInclude(l => l!.Student)
        .Include(f => f.Loan).ThenInclude(l => l!.Book)
        .Include(f => f.Loan).ThenInclude(l => l!.BookCopy).ThenInclude(c => c!.Book);

    [HttpGet("my")]
    public async Task<IActionResult> My([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = Query().Where(f => f.StudentId == CurrentId());
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(f => f.Status == status.Trim());
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(f => f.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<FineDto>(items.Select(ToDto).ToList(), total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpGet]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> All(
        [FromQuery] string? status, [FromQuery] string? chargeType, [FromQuery] string? keyword,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = Query().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(f => f.Status == status.Trim());
        if (!string.IsNullOrWhiteSpace(chargeType)) q = q.Where(f => f.ChargeType == chargeType.Trim());
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim().ToLower();
            q = q.Where(f => (f.Student != null && (f.Student.Username.ToLower().Contains(k) || f.Student.FullName.ToLower().Contains(k)))
                || (f.Loan != null && f.Loan.LoanCode.ToLower().Contains(k)));
        }
        if (from.HasValue) q = q.Where(f => f.CreatedAt >= from.Value);
        if (to.HasValue) q = q.Where(f => f.CreatedAt <= to.Value.AddDays(1).AddSeconds(-1));
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(f => f.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<FineDto>(items.Select(ToDto).ToList(), total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpPost("{id:int}/pay")]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> Pay(int id, FinePayRequest req, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var fine = await Query().FirstOrDefaultAsync(f => f.Id == id, ct);
        if (fine == null) { await tx.RollbackAsync(ct); return Err(this, "NOT_FOUND", "Không tìm thấy khoản phạt.", 404); }
        if (fine.Status != FineStatuses.Unpaid)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "INVALID_STATE", $"Khoản phạt đang ở trạng thái {fine.Status} — không ghi nhận đóng thêm.");
        }
        fine.Status = FineStatuses.Paid;
        fine.PaidDate = DateTime.UtcNow;
        fine.PaymentMethod = string.IsNullOrWhiteSpace(req.PaymentMethod) ? "Tiền mặt" : req.PaymentMethod.Trim();
        fine.CollectedById = CurrentId();
        if (!string.IsNullOrWhiteSpace(req.Note)) fine.Note = req.Note.Trim();
        LoanService.AddNotification(db, fine.StudentId, "FinePaid", "Đã ghi nhận đóng phạt",
            $"Khoản phạt {fine.Amount:N0}đ cho phiếu {fine.Loan?.LoanCode} đã được đóng ({fine.PaymentMethod}).", "Fine", fine.Id);
        LoanService.AddAudit(db, CurrentId(), "FinePaid", "Fine", fine.Id, $"Thu phạt {fine.Amount:N0}đ ({fine.PaymentMethod}) cho phiếu {fine.Loan?.LoanCode}.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(ToDto(fine));
    }

    [HttpPost("{id:int}/waive")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Waive(int id, FineWaiveRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Reason)) return Err(this, "VALIDATION_ERROR", "Lý do miễn phạt là bắt buộc.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var fine = await Query().FirstOrDefaultAsync(f => f.Id == id, ct);
        if (fine == null) { await tx.RollbackAsync(ct); return Err(this, "NOT_FOUND", "Không tìm thấy khoản phạt.", 404); }
        if (fine.Status != FineStatuses.Unpaid)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "INVALID_STATE", $"Khoản phạt đang ở trạng thái {fine.Status} — không miễn được.");
        }
        fine.Status = FineStatuses.Waived;
        fine.WaivedById = CurrentId();
        fine.PaidDate = DateTime.UtcNow;
        fine.Note = $"Miễn phạt: {req.Reason.Trim()}";
        LoanService.AddNotification(db, fine.StudentId, "FineWaived", "Khoản phạt đã được miễn",
            $"Khoản phạt {fine.Amount:N0}đ cho phiếu {fine.Loan?.LoanCode} đã được miễn. Lý do: {req.Reason.Trim()}", "Fine", fine.Id);
        LoanService.AddAudit(db, CurrentId(), "FineWaived", "Fine", fine.Id, $"Miễn phạt {fine.Amount:N0}đ cho phiếu {fine.Loan?.LoanCode}: {req.Reason.Trim()}");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(ToDto(fine));
    }
}
