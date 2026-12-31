using System.Security.Claims;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using LibrarySystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Controllers;

/// <summary>
/// Quản lý bạn đọc/nhân viên (P3). Librarian tạo/sửa/khóa học sinh viên, reset mật khẩu sinh viên;
/// chỉ Admin tạo tài khoản staff, đổi vai trò, reset mật khẩu staff/123456… (Admin mọi trường hợp).
/// Không bao giờ trả/audit mật khẩu thô; mật khẩu tạm chỉ hiển thị một lần trong response tạo/reset (demo khóa học).
/// </summary>
[ApiController]
[Route("api/users")]
[Authorize(Roles = "Librarian,Admin")]
public class UsersController(AppDbContext db, LoanService loans, ReservationService reservations) : ControllerBase
{
    private int CurrentId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole(Roles.Admin);
    private static IActionResult Err(ControllerBase c, string code, string message, int status = 400)
        => c.StatusCode(status, new ErrorResponse(code, message));

    private async Task<UserDto> ToDtoAsync(User u, CancellationToken ct = default)
    {
        int active = await db.Loans.CountAsync(l => l.StudentId == u.Id
            && (l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.ApprovedWaitingPickup || l.Status == LoanStatuses.Overdue || l.Status == LoanStatuses.PendingApproval), ct);
        var fines = await db.Fines.Where(f => f.StudentId == u.Id && f.Status == FineStatuses.Unpaid).ToListAsync(ct);
        return new UserDto(u.Id, u.Username, u.FullName, u.Email, u.Role, u.ClassCode, u.Faculty, u.Phone,
            u.CardIssuedAt, u.CardExpiresAt, u.IsActive, active, fines.Count, fines.Sum(f => f.Amount), u.LockReason);
    }

    private static bool ValidRole(string r) => r is Roles.Student or Roles.Librarian or Roles.Admin;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? keyword, [FromQuery] string? role, [FromQuery] string? status,
        [FromQuery] string? faculty, [FromQuery] string? classCode, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var q = db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(role)) q = q.Where(u => u.Role == role.Trim());
        if (!string.IsNullOrWhiteSpace(faculty)) q = q.Where(u => u.Faculty != null && u.Faculty.Contains(faculty.Trim()));
        if (!string.IsNullOrWhiteSpace(classCode)) q = q.Where(u => u.ClassCode != null && u.ClassCode.Contains(classCode.Trim()));
        if (status?.Trim().ToLowerInvariant() == "active") q = q.Where(u => u.IsActive);
        else if (status?.Trim().ToLowerInvariant() == "locked") q = q.Where(u => !u.IsActive);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim().ToLower();
            q = q.Where(u => u.Username.ToLower().Contains(k) || u.FullName.ToLower().Contains(k) || u.Email.ToLower().Contains(k));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(u => u.Role).ThenBy(u => u.FullName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var dtos = new List<UserDto>();
        foreach (var u in items) dtos.Add(await ToDtoAsync(u, ct));
        return Ok(new PagedResult<UserDto>(dtos, total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detail(int id, CancellationToken ct)
    {
        var user = await db.Users.FindAsync(new object[] { id }, ct);
        if (user == null) return Err(this, "NOT_FOUND", "Không tìm thấy người dùng.", 404);
        await loans.ExpireOverduePickupsAsync(ct);
        await reservations.ExpireReadyAsync(ct);
        var loanQ = loans.QueryAll().Where(l => l.StudentId == id);
        var allLoans = await loanQ.OrderByDescending(l => l.RegistrationDate).Take(50).ToListAsync(ct);
        var fines = await loans.FinesByLoanAsync(allLoans.Select(l => l.Id), ct);
        var today = LoanService.VnToday();
        var active = allLoans.Where(l => LoanService.Normalize(l.Status) == LoanStatuses.Borrowed || LoanService.Normalize(l.Status) == LoanStatuses.ApprovedWaitingPickup).ToList();
        var pending = allLoans.Where(l => LoanService.Normalize(l.Status) == LoanStatuses.PendingApproval).ToList();
        int overdue = allLoans.Count(l => LoanService.IsOverdueLoan(l, today));
        var resList = await db.Reservations.Include(r => r.Student).Include(r => r.Book).Include(r => r.BookCopy)
            .Where(r => r.StudentId == id && (r.Status == ReservationStatuses.Waiting || r.Status == ReservationStatuses.ReadyForPickup))
            .OrderBy(r => r.CreatedAt).ToListAsync(ct);
        foreach (var r in resList) r.Student = user;
        var resDtos = new List<ReservationDto>();
        foreach (var r in resList) resDtos.Add(await reservations.ToDtoAsync(r, ct));
        var fineList = await db.Fines.Include(f => f.Student).Include(f => f.Loan).ThenInclude(l => l!.Student)
            .Include(f => f.Loan).ThenInclude(l => l!.Book).Include(f => f.Loan).ThenInclude(l => l!.BookCopy).ThenInclude(c => c!.Book)
            .Where(f => f.StudentId == id).OrderByDescending(f => f.CreatedAt).Take(50).ToListAsync(ct);
        var fineDtos = fineList.Select(f =>
        {
            var loan = f.Loan; var copy = loan?.BookCopy; var book = loan?.Book ?? copy?.Book;
            return new FineDto(f.Id, f.LoanId, loan?.LoanCode ?? "", f.StudentId, f.Student?.FullName ?? "", f.Student?.Username ?? "",
                book?.Title ?? "", copy?.CopyCode, f.OverdueDays, f.DailyRate, f.Amount, f.Reason, f.Status, f.CreatedAt,
                loan?.DueDate, loan?.ReturnDate, f.PaidDate, f.PaymentMethod, f.CollectedById, f.WaivedById, f.Note, (string.IsNullOrWhiteSpace(f.ChargeType) ? FineChargeTypes.Overdue : f.ChargeType));
        }).ToList();
        return Ok(new ReaderDetailDto(
            await ToDtoAsync(user, ct),
            active.Select(l => loans.ToDto(l, fines.TryGetValue(l.Id, out var f) ? f : null)).ToList(),
            pending.Select(l => loans.ToDto(l, fines.TryGetValue(l.Id, out var f) ? f : null)).ToList(),
            resDtos,
            fineDtos.Where(f => f.Status == FineStatuses.Unpaid).ToList(),
            fineDtos,
            overdue,
            await db.Loans.CountAsync(l => l.StudentId == id, ct)));
    }

    [HttpPost]
    public async Task<IActionResult> Create(UserCreateRequest req, CancellationToken ct)
    {
        string role = string.IsNullOrWhiteSpace(req.Role) ? Roles.Student : req.Role.Trim();
        if (!ValidRole(role)) return Err(this, "VALIDATION_ERROR", "Vai trò không hợp lệ.");
        if (role != Roles.Student && !IsAdmin)
            return Err(this, "FORBIDDEN", "Chỉ Quản trị mới tạo được tài khoản Thủ thư/Quản trị.", 403);
        if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.FullName) || string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
            return Err(this, "VALIDATION_ERROR", "Tên đăng nhập, họ tên, email và mật khẩu là bắt buộc.");
        if (req.Password.Length < 6) return Err(this, "VALIDATION_ERROR", "Mật khẩu tạm phải có ít nhất 6 ký tự.");
        if (await db.Users.AnyAsync(u => u.Username == req.Username.Trim(), ct))
            return Err(this, "DUPLICATE_USERNAME", "Tên đăng nhập đã tồn tại.");
        if (await db.Users.AnyAsync(u => u.Email == req.Email.Trim(), ct))
            return Err(this, "DUPLICATE_EMAIL", "Email đã tồn tại.");

        var user = new User
        {
            Username = req.Username.Trim(),
            FullName = req.FullName.Trim(),
            Email = req.Email.Trim(),
            Role = role,
            ClassCode = req.ClassCode,
            Faculty = req.Faculty,
            Phone = req.Phone,
            CardIssuedAt = req.CardIssuedAt ?? (role == Roles.Student ? DateTime.UtcNow : null),
            CardExpiresAt = req.CardExpiresAt ?? (role == Roles.Student ? DateTime.UtcNow.AddYears(4) : null),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, req.Password);
        db.Users.Add(user);
        LoanService.AddAudit(db, CurrentId(), "UserCreated", "User", null, $"Tạo tài khoản {user.Username} ({role}).");
        await db.SaveChangesAsync(ct);
        // Mật khẩu tạm chỉ trả một lần ở đây (flow demo khóa học); lần đọc sau không bao giờ có.
        return StatusCode(201, new UserCreatedResponse(await ToDtoAsync(user, ct), req.Password));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UserUpdateRequest req, CancellationToken ct)
    {
        var user = await db.Users.FindAsync(new object[] { id }, ct);
        if (user == null) return Err(this, "NOT_FOUND", "Không tìm thấy người dùng.", 404);
        if (string.IsNullOrWhiteSpace(req.FullName) || string.IsNullOrWhiteSpace(req.Email))
            return Err(this, "VALIDATION_ERROR", "Họ tên và email là bắt buộc.");
        if (await db.Users.AnyAsync(u => u.Id != id && u.Email == req.Email.Trim(), ct))
            return Err(this, "DUPLICATE_EMAIL", "Email đã được dùng bởi tài khoản khác.");
        if (user.Role != Roles.Student && !IsAdmin)
            return Err(this, "FORBIDDEN", "Thủ thư chỉ sửa được hồ sơ sinh viên.", 403);
        // Role change: Admin only; Librarian cannot promote/create staff via update.
        if (!string.IsNullOrWhiteSpace(req.Role) && req.Role.Trim() != user.Role)
        {
            if (!IsAdmin) return Err(this, "FORBIDDEN", "Chỉ Quản trị mới thay đổi vai trò.", 403);
            if (!ValidRole(req.Role.Trim())) return Err(this, "VALIDATION_ERROR", "Vai trò không hợp lệ.");
            if (id == CurrentId()) return Err(this, "VALIDATION_ERROR", "Không tự đổi vai trò của chính mình.");
            LoanService.AddAudit(db, CurrentId(), "UserRoleChanged", "User", id, $"Vai trò {user.Role} → {req.Role.Trim()}.");
            user.Role = req.Role.Trim();
        }
        if (req.IsActive.HasValue && req.IsActive.Value != user.IsActive)
        {
            if (!IsAdmin && user.Role != Roles.Student) return Err(this, "FORBIDDEN", "Chỉ Quản trị mới khóa/mở tài khoản nhân viên.");
            user.IsActive = req.IsActive.Value;
            if (user.IsActive) user.LockReason = null; else user.LockReason ??= "Khóa qua cập nhật hồ sơ.";
            LoanService.AddAudit(db, CurrentId(), user.IsActive ? "UserUnlocked" : "UserLocked", "User", id,
                user.IsActive ? "Mở khóa tài khoản." : "Khóa tài khoản qua cập nhật hồ sơ.");
        }
        user.FullName = req.FullName.Trim();
        user.Email = req.Email.Trim();
        user.ClassCode = req.ClassCode;
        user.Faculty = req.Faculty;
        user.Phone = req.Phone;
        user.CardIssuedAt = req.CardIssuedAt;
        user.CardExpiresAt = req.CardExpiresAt;
        user.UpdatedAt = DateTime.UtcNow;
        LoanService.AddAudit(db, CurrentId(), "UserUpdated", "User", id, $"Cập nhật hồ sơ {user.Username}.");
        await db.SaveChangesAsync(ct);
        return Ok(await ToDtoAsync(user, ct));
    }

    [HttpPost("{id:int}/lock")]
    public async Task<IActionResult> Lock(int id, UserLockRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Reason)) return Err(this, "VALIDATION_ERROR", "Lý do khóa thẻ là bắt buộc.");
        var user = await db.Users.FindAsync(new object[] { id }, ct);
        if (user == null) return Err(this, "NOT_FOUND", "Không tìm thấy người dùng.", 404);
        if (id == CurrentId()) return Err(this, "VALIDATION_ERROR", "Không tự khóa tài khoản của mình.");
        if (user.Role != Roles.Student && !IsAdmin)
            return Err(this, "FORBIDDEN", "Thủ thư chỉ khóa được thẻ sinh viên. Tài khoản nhân viên chỉ Quản trị khóa được.", 403);
        if (!user.IsActive) return Ok(await ToDtoAsync(user, ct));
        user.IsActive = false;
        user.LockReason = req.Reason.Trim();
        user.UpdatedAt = DateTime.UtcNow;
        LoanService.AddAudit(db, CurrentId(), "UserLocked", "User", id, $"Khóa tài khoản {user.Username}. Lý do: {user.LockReason}");
        LoanService.AddNotification(db, user.Id, "AccountLocked", "Thẻ bạn đọc đã bị khóa",
            $"Tài khoản của bạn đã bị khóa. Lý do: {user.LockReason}. Vui lòng liên hệ quầy thư viện.", "User", user.Id);
        await db.SaveChangesAsync(ct);
        return Ok(await ToDtoAsync(user, ct));
    }

    [HttpPost("{id:int}/unlock")]
    public async Task<IActionResult> Unlock(int id, UserLockRequest req, CancellationToken ct)
    {
        var user = await db.Users.FindAsync(new object[] { id }, ct);
        if (user == null) return Err(this, "NOT_FOUND", "Không tìm thấy người dùng.", 404);
        if (user.Role != Roles.Student && !IsAdmin)
            return Err(this, "FORBIDDEN", "Thủ thư chỉ mở được thẻ sinh viên. Tài khoản nhân viên chỉ Quản trị mở được.", 403);
        if (user.IsActive) return Ok(await ToDtoAsync(user, ct));
        user.IsActive = true;
        var reason = string.IsNullOrWhiteSpace(req.Reason) ? "Mở khóa thẻ." : req.Reason.Trim();
        user.LockReason = null;
        user.UpdatedAt = DateTime.UtcNow;
        LoanService.AddAudit(db, CurrentId(), "UserUnlocked", "User", id, $"Mở khóa tài khoản {user.Username}. Lý do: {reason}");
        LoanService.AddNotification(db, user.Id, "AccountUnlocked", "Thẻ bạn đọc đã được mở khóa",
            "Tài khoản của bạn đã hoạt động trở lại. Bạn có thể đăng nhập và sử dụng dịch vụ thư viện.", "User", user.Id);
        await db.SaveChangesAsync(ct);
        return Ok(await ToDtoAsync(user, ct));
    }

    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, UserResetPasswordRequest req, CancellationToken ct)
    {
        var user = await db.Users.FindAsync(new object[] { id }, ct);
        if (user == null) return Err(this, "NOT_FOUND", "Không tìm thấy người dùng.", 404);
        // P3 choice: Librarian reset được mật khẩu Student; mật khẩu staff chỉ Admin.
        if (user.Role != Roles.Student && !IsAdmin)
            return Err(this, "FORBIDDEN", "Chỉ Quản trị mới đặt lại mật khẩu cho Thủ thư/Quản trị. Thủ thư chỉ đặt lại được cho sinh viên.", 403);
        if (string.IsNullOrWhiteSpace(req.TemporaryPassword) || req.TemporaryPassword.Length < 6)
            return Err(this, "VALIDATION_ERROR", "Mật khẩu tạm phải có ít nhất 6 ký tự.");
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, req.TemporaryPassword);
        user.UpdatedAt = DateTime.UtcNow;
        LoanService.AddAudit(db, CurrentId(), "PasswordReset", "User", id, $"Đặt lại mật khẩu cho {user.Username}.");
        await db.SaveChangesAsync(ct);
        return Ok(new { message = "Đã đặt lại mật khẩu.", username = user.Username, temporaryPassword = req.TemporaryPassword });
    }
}
