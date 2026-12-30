using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Services;

/// <summary>
/// Nghiệp vụ mượn/trả/phạt (P2). Mọi chuyển trạng thái chạy trong transaction.
/// Quy ước:
/// - Quá hạn được suy diễn (derived) từ Borrowed + DueDate trong quá khứ (giờ VN, theo ngày lịch).
///   Trạng thái lưu trong DB vẫn là Borrowed; hằng Overdue trong seed cũ được chuẩn hóa khi đọc/ghi.
/// - Bản sao chỉ được gán cụ thể khi duyệt (ApprovedWaitingPickup → copy Reserved).
/// - Phạt tính theo ngày lịch VN: trả trong ngày hạn trả = 0 ngày.
/// </summary>
public class LoanService(AppDbContext db)
{
    private static readonly TimeSpan VnOffset = TimeSpan.FromHours(7);

    public static DateTime VnNow() => DateTime.UtcNow.Add(VnOffset);
    public static DateOnly VnToday() => DateOnly.FromDateTime(DateTime.UtcNow.Add(VnOffset));
    public static DateOnly ToVnDate(DateTime utc) => DateOnly.FromDateTime(utc.Add(VnOffset));

    public static int OverdueDaysCalc(DateTime? dueDateUtc, DateTime returnUtc)
    {
        if (dueDateUtc == null) return 0;
        var due = ToVnDate(dueDateUtc.Value);
        var ret = ToVnDate(returnUtc);
        return Math.Max(0, ret.DayNumber - due.DayNumber);
    }

    public static bool IsOverdueLoan(Loan l, DateOnly today)
        => (l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue)
           && l.DueDate != null && ToVnDate(l.DueDate.Value) < today;

    public static string DisplayStatus(Loan l, DateOnly today)
        => IsOverdueLoan(l, today) ? LoanStatuses.Overdue : Normalize(l.Status);

    public static string Normalize(string status)
        => status == LoanStatuses.Overdue ? LoanStatuses.Borrowed : status;

    public async Task<LoanRule> GetRuleAsync(CancellationToken ct = default)
        => await db.LoanRules.FirstOrDefaultAsync(ct)
           ?? new LoanRule { MaxBooks = 5, LoanDays = 14, RenewalDays = 7, MaxRenewals = 1, PickupWindowHours = 48, DailyFine = 5000, BlockOnOverdue = true, BlockOnUnpaidFine = true };

    private static readonly string[] ActiveStatuses =
        { LoanStatuses.PendingApproval, LoanStatuses.ApprovedWaitingPickup, LoanStatuses.Borrowed, LoanStatuses.Overdue };

    /// <summary>Đếm các phiếu đang chiếm quota: PendingApproval + ApprovedWaitingPickup + Borrowed (kể cả quá hạn).</summary>
    public async Task<int> ActiveCountAsync(int studentId, CancellationToken ct = default)
        => await db.Loans.CountAsync(l => l.StudentId == studentId && ActiveStatuses.Contains(l.Status), ct);

    public async Task<bool> HasOverdueAsync(int studentId, CancellationToken ct = default)
    {
        var today = VnToday();
        var loans = await db.Loans.Where(l => l.StudentId == studentId
            && (l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue)).ToListAsync(ct);
        return loans.Any(l => IsOverdueLoan(l, today));
    }

    public async Task<decimal> UnpaidFineTotalAsync(int studentId, CancellationToken ct = default)
        => await db.Fines.Where(f => f.StudentId == studentId && f.Status == FineStatuses.Unpaid).SumAsync(f => f.Amount, ct);

    /// <summary>Kiểm tra đủ điều kiện đăng ký mượn một đầu sách (dùng cho cả preselect UI và re-check khi duyệt).</summary>
    public async Task<EligibilityDto> CheckEligibilityAsync(int studentId, int bookId, CancellationToken ct = default)
    {
        var rule = await GetRuleAsync(ct);
        var student = await db.Users.FindAsync(new object[] { studentId }, ct);
        var checks = new List<EligibilityCheckDto>();
        var today = VnToday();

        bool accountOk = student != null && student.IsActive;
        checks.Add(new("ACCOUNT_ACTIVE", "Tài khoản đang hoạt động", accountOk,
            accountOk ? null : "Tài khoản đã bị khóa hoặc không tồn tại."));

        bool cardOk = student?.CardExpiresAt == null || ToVnDate(student.CardExpiresAt.Value) >= today;
        checks.Add(new("CARD_VALID", "Thẻ bạn đọc còn hạn", cardOk,
            cardOk ? null : $"Thẻ hết hạn ngày {student?.CardExpiresAt:dd/MM/yyyy}."));

        var activeCount = await ActiveCountAsync(studentId, ct);
        bool quotaOk = activeCount < rule.MaxBooks;
        checks.Add(new("QUOTA", $"Chưa vượt giới hạn {rule.MaxBooks} cuốn (đang có {activeCount})", quotaOk,
            quotaOk ? null : $"Bạn đang giữ {activeCount} phiếu — đã đạt giới hạn {rule.MaxBooks} cuốn."));

        bool hasOverdue = await HasOverdueAsync(studentId, ct);
        bool overdueOk = !(rule.BlockOnOverdue && hasOverdue);
        checks.Add(new("NO_OVERDUE", "Không có sách quá hạn", overdueOk,
            overdueOk ? null : "Bạn đang có sách quá hạn. Hãy trả sách trước khi đăng ký mượn mới."));

        decimal unpaid = await UnpaidFineTotalAsync(studentId, ct);
        bool fineOk = !(rule.BlockOnUnpaidFine && unpaid > 0);
        checks.Add(new("NO_UNPAID_FINE", "Không có phạt chưa đóng", fineOk,
            fineOk ? null : $"Bạn còn phạt chưa đóng {unpaid:N0}đ. Hãy đóng phạt tại quầy thư viện."));

        // Trùng đầu sách: đã có phiếu Pending/Approved/Borrowed (hoặc Overdue lưu trữ) cho cùng BookId,
        // hoặc cùng BookCopy thuộc đầu sách này (dữ liệu seed cũ chưa có BookId).
        bool duplicate = await db.Loans.AnyAsync(l => l.StudentId == studentId && ActiveStatuses.Contains(l.Status)
            && (l.BookId == bookId
                || (l.BookId == null && l.BookCopyId != null && db.BookCopies.Any(c => c.Id == l.BookCopyId && c.BookId == bookId))), ct);
        checks.Add(new("NO_DUPLICATE_TITLE", "Chưa đăng ký đầu sách này", !duplicate,
            duplicate ? "Bạn đã có phiếu mượn/đang chờ duyệt cho đầu sách này." : null));

        var book = await db.Books.FindAsync(new object[] { bookId }, ct);
        bool bookOk = book != null && book.IsActive;
        checks.Add(new("BOOK_ACTIVE", "Đầu sách đang lưu hành", bookOk,
            bookOk ? null : "Đầu sách không còn lưu hành."));

        bool hasCopy = bookOk && await db.BookCopies.AnyAsync(c => c.BookId == bookId && c.Status == CopyStatuses.Available, ct);
        checks.Add(new("HAS_AVAILABLE_COPY", "Còn bản sao trống", hasCopy,
            hasCopy ? null : "Hiện không còn bản sao trống. Khi có sách trả về bạn có thể đăng ký đặt trước (phase sau)."));

        return new EligibilityDto(
            Eligible: checks.All(c => c.Passed),
            Checks: checks,
            ActiveCount: activeCount,
            MaxBooks: rule.MaxBooks,
            HasOverdue: hasOverdue,
            HasUnpaidFine: unpaid > 0,
            UnpaidFineTotal: unpaid,
            CardExpiresAt: student?.CardExpiresAt);
    }

    /// <summary>Phiếu hết hạn lấy sách: ApprovedWaitingPickup quá PickupDeadline → Cancelled, nhả bản sao.</summary>
    public async Task<int> ExpireOverduePickupsAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expired = await db.Loans
            .Where(l => l.Status == LoanStatuses.ApprovedWaitingPickup && l.PickupDeadline != null && l.PickupDeadline < now)
            .ToListAsync(ct);
        if (expired.Count == 0) return 0;
        var copyIds = expired.Where(l => l.BookCopyId != null).Select(l => l.BookCopyId!.Value).ToList();
        var copies = await db.BookCopies.Where(c => copyIds.Contains(c.Id)).ToListAsync(ct);
        foreach (var loan in expired)
        {
            loan.Status = LoanStatuses.Cancelled;
            loan.Reason = "Hết hạn lấy sách (48 giờ sau khi duyệt).";
            AddNotification(db, loan.StudentId, "PickupExpired",
                "Phiếu mượn đã bị hủy do hết hạn lấy sách",
                $"Phiếu {loan.LoanCode} đã quá thời hạn lấy sách nên đã bị hủy và bản sao được trả về kệ.", "Loan", loan.Id);
            AddAudit(db, 0, "PickupExpired", "Loan", loan.Id, $"Tự động hủy {loan.LoanCode} do quá hạn lấy sách.");
        }
        foreach (var copy in copies.Where(c => c.Status == CopyStatuses.Reserved)) copy.Status = CopyStatuses.Available;
        await db.SaveChangesAsync(ct);
        return expired.Count;
    }

    public static void AddNotification(AppDbContext db, int userId, string type, string title, string message, string? relatedEntity = null, int? relatedId = null)
        => db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Message = message, RelatedEntity = relatedEntity, RelatedId = relatedId, IsRead = false, CreatedAt = DateTime.UtcNow });

    public static void AddAudit(AppDbContext db, int actorId, string action, string entityType, int? entityId, string? summary)
        => db.AuditLogs.Add(new AuditLog { ActorUserId = actorId, Action = action, EntityType = entityType, EntityId = entityId, Summary = summary, CreatedAt = DateTime.UtcNow });

    public LoanDto ToDto(Loan l, Fine? fine = null)
    {
        var today = VnToday();
        var copy = l.BookCopy;
        var book = l.Book ?? copy?.Book;
        var student = l.Student;
        int overdueDays = 0;
        int daysRemaining = 0;
        if (l.DueDate != null)
        {
            var due = ToVnDate(l.DueDate.Value);
            var effectiveEnd = l.ReturnDate != null ? ToVnDate(l.ReturnDate.Value) : today;
            overdueDays = Math.Max(0, effectiveEnd.DayNumber - due.DayNumber);
            daysRemaining = l.ReturnDate != null ? 0 : due.DayNumber - today.DayNumber;
        }
        return new LoanDto(
            l.Id, l.LoanCode, Normalize(l.Status), DisplayStatus(l, today),
            l.StudentId, student?.FullName ?? "", student?.Username ?? "", student?.ClassCode,
            book?.Id ?? l.BookId, book?.Title ?? "(Đã xóa đầu sách)", book?.Author ?? "", book?.CoverColor,
            copy?.CopyCode, copy?.ShelfLocation ?? book?.ShelfLocation,
            l.RegistrationDate, l.ApprovedDate, l.ApprovedById, l.PickupDeadline,
            l.BorrowDate, l.DueDate, l.ReturnDate, l.RenewalCount, l.Note, l.Reason,
            daysRemaining, IsOverdueLoan(l, today), overdueDays,
            fine?.Amount, fine?.Status, fine?.Id);
    }

    public async Task<Dictionary<int, Fine>> FinesByLoanAsync(IEnumerable<int> loanIds, CancellationToken ct = default)
    {
        var ids = loanIds.ToList();
        var fines = await db.Fines.Where(f => ids.Contains(f.LoanId)).ToListAsync(ct);
        return fines.GroupBy(f => f.LoanId).ToDictionary(g => g.Key, g => g.OrderByDescending(f => f.Id).First());
    }

    private static IQueryable<Loan> LoanQuery(AppDbContext db)
        => db.Loans.Include(l => l.Student).Include(l => l.Book).Include(l => l.BookCopy).ThenInclude(c => c!.Book);

    public IQueryable<Loan> QueryAll() => LoanQuery(db);

    /// <summary>Load một phiếu kèm Student/Book/BookCopy(+Book).</summary>
    public async Task<Loan?> LoadLoanAsync(int id, CancellationToken ct = default)
        => await LoanQuery(db).FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task<Loan?> LoadLoanByCodeAsync(string code, CancellationToken ct = default)
        => await LoanQuery(db).FirstOrDefaultAsync(l => l.LoanCode == code, ct);

    public async Task<string> NextLoanCodeAsync(CancellationToken ct = default)
    {
        var today = VnToday();
        var prefix = $"PM{today.Year:D4}{today.Month:D2}";
        var count = await db.Loans.CountAsync(l => l.LoanCode.StartsWith(prefix), ct) + 1;
        var code = $"{prefix}{count:D3}";
        var guard = 0;
        while (await db.Loans.AnyAsync(l => l.LoanCode == code, ct) && guard++ < 1000)
        {
            count++;
            code = $"{prefix}{count:D3}";
        }
        return code;
    }
}
