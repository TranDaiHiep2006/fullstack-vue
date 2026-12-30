using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace LibrarySystem.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, IConfiguration cfg) : ControllerBase
{
    private int CurrentId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static IActionResult Err(ControllerBase c, string code, string message, int status = 400)
        => c.StatusCode(status, new ErrorResponse(code, message));

    private async Task<UserDto> ToUserDtoAsync(User u)
    {
        int active = await db.Loans.CountAsync(l => l.StudentId == u.Id
            && (l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.ApprovedWaitingPickup || l.Status == LoanStatuses.Overdue));
        var fines = await db.Fines.Where(f => f.StudentId == u.Id && f.Status == FineStatuses.Unpaid).ToListAsync();
        return new UserDto(u.Id, u.Username, u.FullName, u.Email, u.Role, u.ClassCode, u.Faculty, u.Phone,
            u.CardIssuedAt, u.CardExpiresAt, u.IsActive, active, fines.Count, fines.Sum(f => f.Amount), u.LockReason);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.Username == req.Username);
        if (user == null || !user.IsActive
            || new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
        {
            return Err(this, "INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không đúng.", 401);
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!));
        var expires = DateTime.UtcNow.AddHours(double.TryParse(cfg["Jwt:ExpiryHours"], out var h) ? h : 8);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("fullName", user.FullName),
        };
        var jwt = new JwtSecurityToken(cfg["Jwt:Issuer"], cfg["Jwt:Audience"], claims,
            expires: expires, signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        var token = new JwtSecurityTokenHandler().WriteToken(jwt);
        return Ok(new LoginResponse(token, expires, await ToUserDtoAsync(user)));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var user = await db.Users.FindAsync(CurrentId());
        if (user == null) return Err(this, "NOT_FOUND", "Không tìm thấy người dùng.", 404);
        return Ok(await ToUserDtoAsync(user));
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest req)
    {
        if (req.NewPassword.Length < 6) return Err(this, "VALIDATION_ERROR", "Mật khẩu mới phải có ít nhất 6 ký tự.");
        var user = await db.Users.FindAsync(CurrentId());
        if (user == null) return Err(this, "NOT_FOUND", "Không tìm thấy người dùng.", 404);
        if (new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, req.CurrentPassword) == PasswordVerificationResult.Failed)
            return Err(this, "INVALID_CREDENTIALS", "Mật khẩu hiện tại không đúng.", 401);
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, req.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(new { message = "Đổi mật khẩu thành công." });
    }
}
