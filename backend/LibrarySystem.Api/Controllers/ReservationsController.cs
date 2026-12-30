using System.Security.Claims;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using LibrarySystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Controllers;

/// <summary>Đặt trước P3: sinh viên tạo/hủy của mình; thủ thư xem hàng chờ, hủy có lý do, xác nhận lấy → phiếu Borrowed.</summary>
[ApiController]
[Route("api/reservations")]
[Authorize]
public class ReservationsController(AppDbContext db, ReservationService reservations) : ControllerBase
{
    private int CurrentId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsStaff => User.IsInRole(Roles.Librarian) || User.IsInRole(Roles.Admin);
    private static IActionResult Err(ControllerBase c, string code, string message, int status = 400)
        => c.StatusCode(status, new ErrorResponse(code, message));

    [HttpGet("eligibility")]
    public async Task<IActionResult> Eligibility([FromQuery] int bookId, CancellationToken ct)
    {
        if (bookId <= 0) return Err(this, "VALIDATION_ERROR", "Thiếu mã đầu sách.");
        if (IsStaff) return Ok(new ReservationEligibilityDto(false, false, false, false, 0, 0, 0, null, null,
            new List<EligibilityCheckDto> { new("STAFF", "Đặt trước dành cho sinh viên", false, "Tài khoản nhân viên không đặt trước sách.") }));
        await reservations.ExpireReadyAsync(ct);
        return Ok(await reservations.CheckAsync(CurrentId(), bookId, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Create(ReservationCreateRequest req, CancellationToken ct)
    {
        if (IsStaff) return Err(this, "FORBIDDEN", "Tài khoản nhân viên không đặt trước sách. Hãy dùng tài khoản sinh viên.", 403);
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var (dto, code, message) = await reservations.CreateAsync(CurrentId(), req.BookId, ct);
        if (dto == null) { if (tx != null) await tx.RollbackAsync(ct); return Err(this, code!, message!, code == "NOT_FOUND" ? 404 : 400); }
        if (tx != null) await tx.CommitAsync(ct);
        return StatusCode(201, dto);
    }

    [HttpGet("my")]
    public async Task<IActionResult> My([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        await reservations.ExpireReadyAsync(ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var q = db.Reservations.Include(r => r.Student).Include(r => r.Book).Include(r => r.BookCopy)
            .Where(r => r.StudentId == CurrentId()).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(r => r.Status == status.Trim());
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(r => r.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var dtos = new List<ReservationDto>();
        foreach (var r in items) dtos.Add(await reservations.ToDtoAsync(r, ct));
        return Ok(new PagedResult<ReservationDto>(dtos, total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpPost("my/{id:int}/cancel")]
    public async Task<IActionResult> CancelMine(int id, CancellationToken ct)
    {
        if (IsStaff) return Err(this, "FORBIDDEN", "Hãy dùng tài khoản sinh viên để hủy đặt trước của mình.", 403);
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var own = await db.Reservations.FirstOrDefaultAsync(r => r.Id == id && r.StudentId == CurrentId(), ct);
        if (own == null) { if (tx != null) await tx.RollbackAsync(ct); return Err(this, "NOT_FOUND", "Không tìm thấy lượt đặt trước.", 404); }
        var (dto, code, message) = await reservations.CancelAsync(id, CurrentId(), byStaff: false, reason: null, ct);
        if (dto == null) { if (tx != null) await tx.RollbackAsync(ct); return Err(this, code!, message!, code == "NOT_FOUND" ? 404 : 400); }
        if (tx != null) await tx.CommitAsync(ct);
        return Ok(dto);
    }

    [HttpGet]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> All([FromQuery] string? status, [FromQuery] string? keyword,
        [FromQuery] int? bookId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        await reservations.ExpireReadyAsync(ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var q = db.Reservations.Include(r => r.Student).Include(r => r.Book).Include(r => r.BookCopy).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(r => r.Status == status.Trim());
        if (bookId.HasValue) q = q.Where(r => r.BookId == bookId.Value);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim().ToLower();
            q = q.Where(r => (r.Student != null && (r.Student.Username.ToLower().Contains(k) || r.Student.FullName.ToLower().Contains(k)))
                || (r.Book != null && r.Book.Title.ToLower().Contains(k))
                || (r.BookCopy != null && r.BookCopy.CopyCode.ToLower().Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(r => r.BookId).ThenBy(r => r.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var dtos = new List<ReservationDto>();
        foreach (var r in items) dtos.Add(await reservations.ToDtoAsync(r, ct));
        return Ok(new PagedResult<ReservationDto>(dtos, total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> CancelStaff(int id, ReservationCancelRequest? req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req?.Reason)) return Err(this, "VALIDATION_ERROR", "Lý do hủy bắt buộc khi thủ thư hủy đặt trước.");
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var (dto, code, message) = await reservations.CancelAsync(id, CurrentId(), byStaff: true, req.Reason, ct);
        if (dto == null) { if (tx != null) await tx.RollbackAsync(ct); return Err(this, code!, message!, code == "NOT_FOUND" ? 404 : 400); }
        if (tx != null) await tx.CommitAsync(ct);
        return Ok(dto);
    }

    [HttpPost("{id:int}/pickup")]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> Pickup(int id, CancellationToken ct)
    {
        var (dto, code, message) = await reservations.PickupAsync(id, CurrentId(), ct);
        if (dto == null) return Err(this, code!, message!, code == "NOT_FOUND" ? 404 : 400);
        return Ok(dto);
    }
}
