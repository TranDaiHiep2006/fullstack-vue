using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Services;

/// <summary>
/// Dọn dữ liệu demo/smoke (P4). Chỉ xóa bản ghi đánh dấu rõ ràng bằng tiền tố
/// "P3 Smoke" / "P3 Reader" / "P3 Renew" / tài khoản smoke đã khóa đánh dấu trong FullName/LockReason,
/// cùng các bản ghi con (phiếu, đặt trước, phạt, thông báo) của chúng. Không xóa dữ liệu seed thật.
/// Reset toàn bộ demo DB nằm ở endpoint riêng, có guard Development + xác nhận tường minh.
/// </summary>
public class DemoService(AppDbContext db, LoanService loans)
{
    public static readonly string[] SmokeMarkers = { "P3 Smoke", "P3 Reader", "P3 Renew", "P4 Smoke" };
    public const string CleanupConfirmationPhrase = "CLEAN_SMOKE_DATA";
    public const string ResetConfirmationPhrase = "RESET_DEMO_DATA";

    private static bool IsSmoke(string? s) => s != null && SmokeMarkers.Any(m => s.Contains(m, StringComparison.OrdinalIgnoreCase));

    public async Task<CountSnapshotDto> SnapshotAsync(CancellationToken ct)
    {
        var today = LoanService.VnToday();
        var borrowed = await db.Loans.Where(l => l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue).ToListAsync(ct);
        return new CountSnapshotDto(
            await db.Books.CountAsync(ct),
            await db.Books.CountAsync(b => b.IsActive, ct),
            await db.BookCopies.CountAsync(ct),
            await db.BookCopies.CountAsync(c => c.Status == CopyStatuses.Available, ct),
            await db.Users.CountAsync(ct),
            await db.Users.CountAsync(u => u.IsActive && u.Role == Roles.Student, ct),
            await db.Users.CountAsync(u => !u.IsActive, ct),
            borrowed.Count,
            await db.Loans.CountAsync(l => l.Status == LoanStatuses.PendingApproval, ct),
            await db.Loans.CountAsync(l => l.Status == LoanStatuses.ApprovedWaitingPickup, ct),
            borrowed.Count(l => LoanService.IsOverdueLoan(l, today)),
            await db.Reservations.CountAsync(r => r.Status == ReservationStatuses.Waiting, ct),
            await db.Reservations.CountAsync(r => r.Status == ReservationStatuses.ReadyForPickup, ct));
    }

    /// <summary>Xóa đúng các bản ghi smoke theo tiền tố; trả counts trước/sau và danh sách đã xóa.</summary>
    public async Task<DemoCleanupResultDto> CleanupSmokeAsync(int actorId, CancellationToken ct)
    {
        var before = await SnapshotAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Lọc trong bộ nhớ: Any trên mảng hằng với Contains theo cột không dịch được ở mọi provider (InMemory/SQL Server).
        var smokeBooks = (await db.Books.Include(b => b.Copies).ToListAsync(ct))
            .Where(b => IsSmoke(b.Title) || IsSmoke(b.Author)).ToList();
        var smokeBookIds = smokeBooks.Select(b => b.Id).ToList();
        var smokeCopies = await db.BookCopies.Where(c => smokeBookIds.Contains(c.BookId)).ToListAsync(ct);
        var smokeCopyIds = smokeCopies.Select(c => c.Id).ToList();

        var smokeUsers = (await db.Users.ToListAsync(ct))
            .Where(u => IsSmoke(u.FullName) || IsSmoke(u.Username) || IsSmoke(u.LockReason)
                     || SmokeMarkers.Any(m => (u.Email ?? "").Contains(m)))
            .ToList();
        var smokeUserIds = smokeUsers.Select(u => u.Id).ToList();

        var smokeLoans = await db.Loans.Where(l => smokeUserIds.Contains(l.StudentId)
            || (l.BookId != null && smokeBookIds.Contains(l.BookId.Value))
            || (l.BookCopyId != null && smokeCopyIds.Contains(l.BookCopyId.Value))).ToListAsync(ct);
        var smokeLoanIds = smokeLoans.Select(l => l.Id).ToList();

        var fines = await db.Fines.Where(f => smokeUserIds.Contains(f.StudentId) || smokeLoanIds.Contains(f.LoanId)).ToListAsync(ct);
        var reservations = await db.Reservations.Where(r => smokeUserIds.Contains(r.StudentId) || smokeBookIds.Contains(r.BookId)).ToListAsync(ct);
        var notifications = await db.Notifications.Where(n => smokeUserIds.Contains(n.UserId)
            || (n.RelatedEntity == "Loan" && n.RelatedId != null && smokeLoanIds.Contains(n.RelatedId.Value))).ToListAsync(ct);

        db.Fines.RemoveRange(fines);
        db.Reservations.RemoveRange(reservations);
        db.Loans.RemoveRange(smokeLoans);
        db.Notifications.RemoveRange(notifications);
        db.BookCopies.RemoveRange(smokeCopies);
        db.Books.RemoveRange(smokeBooks);
        db.Users.RemoveRange(smokeUsers);

        LoanService.AddAudit(db, actorId, "DemoSmokeCleanup", "System", null,
            $"Dọn dữ liệu smoke: xóa {smokeBooks.Count} đầu sách, {smokeCopies.Count} bản sao, {smokeUsers.Count} tài khoản, {smokeLoans.Count} phiếu mượn, {reservations.Count} đặt trước, {fines.Count} khoản phạt.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var after = await SnapshotAsync(ct);
        return new DemoCleanupResultDto(before, after, smokeBooks.Count, smokeUsers.Count, smokeCopies.Count,
            smokeLoans.Count, reservations.Count, fines.Count,
            smokeBooks.Select(b => b.Title).ToList(), smokeUsers.Select(u => u.Username).ToList());
    }
}
