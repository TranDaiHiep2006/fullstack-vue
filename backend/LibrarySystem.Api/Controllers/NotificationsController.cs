using System.Security.Claims;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Controllers;

/// <summary>Thông báo của sinh viên: danh sách, đánh dấu đã đọc một/all. Chỉ dữ liệu thật.</summary>
[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController(AppDbContext db) : ControllerBase
{
    private int CurrentId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static NotificationDto ToDto(Models.Notification n) =>
        new(n.Id, n.Type, n.Title, n.Message, n.RelatedEntity, n.RelatedId, n.IsRead, n.CreatedAt);

    [HttpGet("my")]
    public async Task<IActionResult> My([FromQuery] bool? unreadOnly, [FromQuery] int page = 1, [FromQuery] int pageSize = 30, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = db.Notifications.Where(n => n.UserId == CurrentId());
        if (unreadOnly == true) q = q.Where(n => !n.IsRead);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(n => n.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<NotificationDto>(items.Select(ToDto).ToList(), total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpGet("my/unread-count")]
    public async Task<IActionResult> UnreadCount(CancellationToken ct)
        => Ok(new { count = await db.Notifications.CountAsync(n => n.UserId == CurrentId() && !n.IsRead, ct) });

    [HttpPost("my/{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == CurrentId(), ct);
        if (n == null) return StatusCode(404, new ErrorResponse("NOT_FOUND", "Không tìm thấy thông báo."));
        n.IsRead = true;
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(n));
    }

    [HttpPost("my/read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        var items = await db.Notifications.Where(n => n.UserId == CurrentId() && !n.IsRead).ToListAsync(ct);
        foreach (var n in items) n.IsRead = true;
        await db.SaveChangesAsync(ct);
        return Ok(new { updated = items.Count });
    }
}
