using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Services;

/// <summary>
/// Nghiệp vụ đặt trước (P3): hàng chờ FIFO theo thời điểm tạo.
/// Quy tắc quota: phiếu mượn đang hoạt động + lượt ReadyForPickup tính vào hạn mức;
/// lượt Waiting chưa tính vì chưa giữ bản sao. Khi bản sao về kệ (trả sách/hủy/hết hạn lấy),
/// bản sao được gán cho lượt Waiting đầu tiên; không có người chờ thì về Available.
/// Mọi thao tác thay đổi trạng thái chạy trong transaction do controller mở (hoặc tự mở khi relational).
/// </summary>
public class ReservationService(AppDbContext db, LoanService loans)
{
    public static string DisplayStatus(string status) => status switch
    {
        ReservationStatuses.Waiting => "Waiting",
        ReservationStatuses.ReadyForPickup => "ReadyForPickup",
        ReservationStatuses.Fulfilled => "Fulfilled",
        ReservationStatuses.Cancelled => "Cancelled",
        ReservationStatuses.Expired => "Expired",
        _ => status,
    };

    private IQueryable<Reservation> Query() => db.Reservations
        .Include(r => r.Student).Include(r => r.Book).Include(r => r.BookCopy);

    public async Task<Reservation?> LoadAsync(int id, CancellationToken ct = default)
        => await Query().FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<int> QueuePositionAsync(int bookId, int reservationId, CancellationToken ct = default)
    {
        var ids = await db.Reservations
            .Where(r => r.BookId == bookId && (r.Status == ReservationStatuses.Waiting || r.Status == ReservationStatuses.ReadyForPickup))
            .OrderBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .Select(r => r.Id).ToListAsync(ct);
        int idx = ids.IndexOf(reservationId);
        return idx < 0 ? 0 : idx + 1;
    }

    public async Task<ReservationDto> ToDtoAsync(Reservation r, CancellationToken ct = default)
    {
        int pos = (r.Status == ReservationStatuses.Waiting || r.Status == ReservationStatuses.ReadyForPickup)
            ? await QueuePositionAsync(r.BookId, r.Id, ct) : r.QueuePosition;
        int queueLen = await db.Reservations.CountAsync(x => x.BookId == r.BookId
            && (x.Status == ReservationStatuses.Waiting || x.Status == ReservationStatuses.ReadyForPickup), ct);
        var book = r.Book;
        return new ReservationDto(
            r.Id, r.StudentId, r.Student?.FullName ?? "", r.Student?.Username ?? "", r.Student?.ClassCode,
            book?.Id ?? r.BookId, book?.Title ?? "(Đã ngừng hiển thị)", book?.Author ?? "", book?.CoverColor,
            r.BookCopy?.CopyCode, r.Status, DisplayStatus(r.Status),
            r.CreatedAt, r.PickupDeadline, r.ExpiryDate, pos, queueLen, r.Reason, r.LoanId);
    }

    /// <summary>Kiểm tra điều kiện đặt trước một đầu sách cho sinh viên (hiển thị UI + dùng lại khi tạo).</summary>
    public async Task<ReservationEligibilityDto> CheckAsync(int studentId, int bookId, CancellationToken ct = default)
    {
        var rule = await loans.GetRuleAsync(ct);
        var student = await db.Users.FindAsync(new object[] { studentId }, ct);
        var checks = new List<EligibilityCheckDto>();
        var today = LoanService.VnToday();

        bool accountOk = student != null && student.IsActive;
        checks.Add(new("ACCOUNT_ACTIVE", "Tài khoản đang hoạt động", accountOk,
            accountOk ? null : "Tài khoản đã bị khóa. Hãy liên hệ quầy thư viện."));

        bool cardOk = student?.CardExpiresAt == null || LoanService.ToVnDate(student.CardExpiresAt.Value) >= today;
        checks.Add(new("CARD_VALID", "Thẻ bạn đọc còn hạn", cardOk,
            cardOk ? null : $"Thẻ hết hạn ngày {student?.CardExpiresAt:dd/MM/yyyy}."));

        var quota = await loans.QuotaCountAsync(studentId, ct);
        bool quotaOk = quota < rule.MaxBooks;
        checks.Add(new("QUOTA", $"Chưa vượt giới hạn {rule.MaxBooks} cuốn (đang có {quota} cuốn tính quota)", quotaOk,
            quotaOk ? null : $"Bạn đang giữ {quota} cuốn tính quota — đã đạt giới hạn {rule.MaxBooks} cuốn."));

        bool hasOverdue = await loans.HasOverdueAsync(studentId, ct);
        bool overdueOk = !(rule.BlockOnOverdue && hasOverdue);
        checks.Add(new("NO_OVERDUE", "Không có sách quá hạn", overdueOk,
            overdueOk ? null : "Bạn đang có sách quá hạn. Hãy trả sách trước khi đặt trước."));

        decimal unpaid = await loans.UnpaidFineTotalAsync(studentId, ct);
        bool fineOk = !(rule.BlockOnUnpaidFine && unpaid > 0);
        checks.Add(new("NO_UNPAID_FINE", "Không có phạt chưa đóng", fineOk,
            fineOk ? null : $"Bạn còn phạt chưa đóng {unpaid:N0}đ. Hãy đóng phạt tại quầy thư viện."));

        var activeLoanStatuses = new[] { LoanStatuses.PendingApproval, LoanStatuses.ApprovedWaitingPickup, LoanStatuses.Borrowed, LoanStatuses.Overdue };
        bool hasLoan = await db.Loans.AnyAsync(l => l.StudentId == studentId && activeLoanStatuses.Contains(l.Status)
            && (l.BookId == bookId || (l.BookId == null && l.BookCopyId != null && db.BookCopies.Any(c => c.Id == l.BookCopyId && c.BookId == bookId))), ct);
        checks.Add(new("NO_ACTIVE_LOAN_TITLE", "Chưa mượn/đăng ký đầu sách này", !hasLoan,
            hasLoan ? "Bạn đã có phiếu mượn hoặc đăng ký chờ duyệt cho đầu sách này." : null));

        bool already = await db.Reservations.AnyAsync(r => r.StudentId == studentId && r.BookId == bookId
            && (r.Status == ReservationStatuses.Waiting || r.Status == ReservationStatuses.ReadyForPickup), ct);
        checks.Add(new("NO_DUPLICATE_RESERVATION", "Chưa đặt trước đầu sách này", !already,
            already ? "Bạn đã có lượt đặt trước đang hoạt động cho đầu sách này." : null));

        var book = await db.Books.FindAsync(new object[] { bookId }, ct);
        bool bookOk = book != null && book.IsActive;
        checks.Add(new("BOOK_ACTIVE", "Đầu sách đang lưu hành", bookOk,
            bookOk ? null : "Đầu sách không còn lưu hành."));

        bool outOfStock = bookOk && !await db.BookCopies.AnyAsync(c => c.BookId == bookId && c.Status == CopyStatuses.Available, ct);
        checks.Add(new("OUT_OF_STOCK", "Đầu sách đang hết sách (đặt trước chỉ dành cho sách hết)", outOfStock,
            outOfStock ? null : "Đầu sách còn bản sao trống — hãy đăng ký mượn thường thay vì đặt trước."));

        int waiting = await db.Reservations.CountAsync(r => r.BookId == bookId && r.Status == ReservationStatuses.Waiting, ct);
        int ready = await db.Reservations.CountAsync(r => r.BookId == bookId && r.Status == ReservationStatuses.ReadyForPickup, ct);
        var mine = await db.Reservations.Where(r => r.StudentId == studentId && r.BookId == bookId
            && (r.Status == ReservationStatuses.Waiting || r.Status == ReservationStatuses.ReadyForPickup))
            .OrderBy(r => r.CreatedAt).FirstOrDefaultAsync(ct);
        int? myPos = mine == null ? null : await QueuePositionAsync(bookId, mine.Id, ct);

        bool can = checks.All(c => c.Passed);
        return new ReservationEligibilityDto(can, outOfStock, already, hasLoan,
            waiting + ready, waiting, ready, myPos, mine?.Status, checks);
    }

    /// <summary>Tạo lượt đặt trước (Waiting). Trả về (dto, null) khi thành công hoặc (null, lỗi) khi bị chặn.</summary>
    public async Task<(ReservationDto? Dto, string? Code, string? Message)> CreateAsync(int studentId, int bookId, CancellationToken ct = default)
    {
        var book = await db.Books.FindAsync(new object[] { bookId }, ct);
        if (book == null || !book.IsActive) return (null, "NOT_FOUND", "Không tìm thấy đầu sách.");
        await ExpireReadyAsync(ct);
        var elig = await CheckAsync(studentId, bookId, ct);
        if (!elig.CanReserve)
        {
            var first = elig.Checks.FirstOrDefault(c => !c.Passed);
            string code = first?.Code switch
            {
                "OUT_OF_STOCK" => "COPIES_AVAILABLE",
                "NO_DUPLICATE_RESERVATION" => "ALREADY_RESERVED",
                "NO_ACTIVE_LOAN_TITLE" => "DUPLICATE_TITLE",
                _ => "NOT_ELIGIBLE",
            };
            return (null, code, first?.Detail ?? "Bạn chưa đủ điều kiện đặt trước đầu sách này.");
        }
        var res = new Reservation
        {
            StudentId = studentId,
            BookId = bookId,
            CreatedAt = DateTime.UtcNow,
            Status = ReservationStatuses.Waiting,
            QueuePosition = 0,
        };
        db.Reservations.Add(res);
        LoanService.AddAudit(db, studentId, "ReservationCreated", "Reservation", null,
            $"Sinh viên đặt trước “{book.Title}”.");
        await db.SaveChangesAsync(ct);
        await loans.RefreshQueuePositionsAsync(ct);
        await db.SaveChangesAsync(ct);
        var loaded = await LoadAsync(res.Id, ct);
        LoanService.AddNotification(db, studentId, "ReservationCreated", "Đã đặt trước sách thành công",
            $"Bạn đã đặt trước “{book.Title}”. Vị trí hàng chờ: {loaded!.QueuePosition}. Thư viện sẽ thông báo khi có sách.", "Reservation", res.Id);
        await db.SaveChangesAsync(ct);
        return (await ToDtoAsync(loaded, ct), null, null);
    }

    /// <summary>Hủy lượt đặt trước. Student tự hủy lượt của mình; staff hủy phải kèm lý do (controller kiểm tra).</summary>
    public async Task<(ReservationDto? Dto, string? Code, string? Message)> CancelAsync(int id, int actorId, bool byStaff, string? reason, CancellationToken ct = default)
    {
        var res = await LoadAsync(id, ct);
        if (res == null) return (null, "NOT_FOUND", "Không tìm thấy lượt đặt trước.");
        if (res.Status != ReservationStatuses.Waiting && res.Status != ReservationStatuses.ReadyForPickup)
            return (null, "INVALID_STATE", "Chỉ hủy được lượt đặt trước đang chờ hoặc đang chờ lấy sách.");
        bool wasReady = res.Status == ReservationStatuses.ReadyForPickup;
        var copy = res.BookCopyId != null ? await db.BookCopies.FindAsync(new object[] { res.BookCopyId.Value }, ct) : null;
        res.Status = ReservationStatuses.Cancelled;
        res.Reason = string.IsNullOrWhiteSpace(reason) ? (byStaff ? "Thủ thư hủy đặt trước." : "Sinh viên hủy đặt trước.") : reason.Trim();
        res.BookCopyId = null;
        res.PickupDeadline = null;
        res.ExpiryDate = null;
        if (wasReady && copy != null && copy.Status == CopyStatuses.Reserved)
            await loans.AssignCopyToNextWaitingAsync(res.BookId, copy, actorId, ct);
        LoanService.AddAudit(db, actorId, byStaff ? "ReservationCancelledByStaff" : "ReservationCancelled", "Reservation", res.Id,
            $"Hủy đặt trước #{res.Id}: {res.Reason}");
        if (byStaff)
            LoanService.AddNotification(db, res.StudentId, "ReservationCancelled", "Lượt đặt trước đã bị hủy",
                $"Lượt đặt trước của bạn đã bị hủy. Lý do: {res.Reason}", "Reservation", res.Id);
        await db.SaveChangesAsync(ct);
        await loans.RefreshQueuePositionsAsync(ct);
        await db.SaveChangesAsync(ct);
        return (await ToDtoAsync(res, ct), null, null);
    }

    /// <summary>Lazy expiration: lượt ReadyForPickup quá hạn → Expired, bản sao chuyển người tiếp theo hoặc về kệ.</summary>
    public async Task<int> ExpireReadyAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expired = await db.Reservations
            .Where(r => r.Status == ReservationStatuses.ReadyForPickup && r.PickupDeadline != null && r.PickupDeadline < now)
            .ToListAsync(ct);
        if (expired.Count == 0) return 0;
        foreach (var res in expired)
        {
            var copy = res.BookCopyId != null ? await db.BookCopies.FindAsync(new object[] { res.BookCopyId.Value }, ct) : null;
            res.Status = ReservationStatuses.Expired;
            res.Reason = "Hết hạn lấy sách đặt trước.";
            var bookId = res.BookId;
            res.BookCopyId = null;
            LoanService.AddNotification(db, res.StudentId, "ReservationExpired", "Lượt đặt trước đã hết hạn lấy",
                "Thời hạn lấy sách đặt trước của bạn đã hết. Lượt đặt trước đã bị hủy; bản sao được chuyển cho bạn đọc tiếp theo hoặc về kệ.", "Reservation", res.Id);
            LoanService.AddAudit(db, 0, "ReservationExpired", "Reservation", res.Id, "Tự động hủy do quá hạn lấy sách đặt trước.");
            if (copy != null && copy.Status == CopyStatuses.Reserved)
                await loans.AssignCopyToNextWaitingAsync(bookId, copy, 0, ct);
        }
        await db.SaveChangesAsync(ct);
        await loans.RefreshQueuePositionsAsync(ct);
        await db.SaveChangesAsync(ct);
        return expired.Count;
    }

    /// <summary>Xác nhận lấy sách từ đặt trước: tạo Loan Borrowed bình thường, reservation Fulfilled, bản sao Borrowed.</summary>
    public async Task<(LoanDto? Dto, string? Code, string? Message)> PickupAsync(int reservationId, int actorId, CancellationToken ct = default)
    {
        await ExpireReadyAsync(ct);
        var res = await LoadAsync(reservationId, ct);
        if (res == null) return (null, "NOT_FOUND", "Không tìm thấy lượt đặt trước.");
        if (res.Status != ReservationStatuses.ReadyForPickup)
            return (null, "INVALID_STATE", "Chỉ lấy được sách cho lượt đặt trước đang ở trạng thái chờ lấy (ReadyForPickup).");
        if (res.BookCopyId == null) return (null, "VALIDATION_ERROR", "Lượt đặt trước chưa được gán bản sao.");
        var copy = await db.BookCopies.FindAsync(new object[] { res.BookCopyId.Value }, ct);
        if (copy == null || copy.Status != CopyStatuses.Reserved)
            return (null, "COPY_NOT_RESERVED", "Bản sao không còn ở trạng thái chờ lấy (Reserved).");

        // Kiểm tra lại điều kiện cơ bản tại quầy (không tính quota: lượt Ready đã tính quota khi xếp hàng/chờ lấy).
        var student = await db.Users.FindAsync(new object[] { res.StudentId }, ct);
        if (student == null || !student.IsActive)
            return (null, "ACCOUNT_LOCKED", "Tài khoản bạn đọc đã bị khóa — không giao sách được.");
        if (student.CardExpiresAt != null && LoanService.ToVnDate(student.CardExpiresAt.Value) < LoanService.VnToday())
            return (null, "CARD_EXPIRED", "Thẻ bạn đọc đã hết hạn — không giao sách được.");
        var rule = await loans.GetRuleAsync(ct);
        if (rule.BlockOnUnpaidFine && await loans.UnpaidFineTotalAsync(res.StudentId, ct) > 0)
            return (null, "NOT_ELIGIBLE", "Bạn đọc còn phạt chưa đóng — hãy đóng phạt trước khi lấy sách.");
        if (rule.BlockOnOverdue && await loans.HasOverdueAsync(res.StudentId, ct))
            return (null, "NOT_ELIGIBLE", "Bạn đọc đang có sách quá hạn — hãy trả sách trước khi lấy sách mới.");
        bool dupLoan = await db.Loans.AnyAsync(l => l.StudentId == res.StudentId
            && (l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue || l.Status == LoanStatuses.ApprovedWaitingPickup || l.Status == LoanStatuses.PendingApproval)
            && (l.BookId == res.BookId || (l.BookId == null && l.BookCopyId != null && db.BookCopies.Any(c => c.Id == l.BookCopyId && c.BookId == res.BookId))), ct);
        if (dupLoan) return (null, "DUPLICATE_TITLE", "Bạn đọc đã có phiếu mượn đang hoạt động cho đầu sách này.");

        var now = DateTime.UtcNow;
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        res = await LoadAsync(reservationId, ct)!;
        copy = await db.BookCopies.FindAsync(new object[] { res!.BookCopyId!.Value }, ct)!;
        var loan = new Loan
        {
            LoanCode = await loans.NextLoanCodeAsync(ct),
            StudentId = res.StudentId,
            BookId = res.BookId,
            BookCopyId = copy!.Id,
            RegistrationDate = res.CreatedAt,
            ApprovedDate = now,
            ApprovedById = actorId,
            BorrowDate = now,
            DueDate = now.AddDays(rule.LoanDays),
            Status = LoanStatuses.Borrowed,
            Note = $"Lấy sách từ đặt trước #{res.Id}.",
        };
        db.Loans.Add(loan);
        await db.SaveChangesAsync(ct); // lấy Loan.Id

        res.Status = ReservationStatuses.Fulfilled;
        res.FulfilledAt = now;
        res.LoanId = loan.Id;
        copy.Status = CopyStatuses.Borrowed;
        LoanService.AddNotification(db, res.StudentId, "ReservationFulfilled", "Đã lấy sách từ lượt đặt trước",
            $"Bạn đã lấy sách cho phiếu {loan.LoanCode}. Hạn trả: {loan.DueDate:dd/MM/yyyy}.", "Loan", loan.Id);
        LoanService.AddAudit(db, actorId, "ReservationPickup", "Reservation", res.Id,
            $"Lấy sách từ đặt trước #{res.Id} → phiếu {loan.LoanCode}, bản sao {copy.CopyCode}, hạn trả {loan.DueDate:dd/MM/yyyy}.");
        await db.SaveChangesAsync(ct);
        await loans.RefreshQueuePositionsAsync(ct);
        await db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);
        var loaded = await loans.LoadLoanAsync(loan.Id, ct);
        return (loans.ToDto(loaded!), null, null);
    }
}
