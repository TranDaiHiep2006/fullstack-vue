using System.Security.Claims;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using LibrarySystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Controllers;

/// <summary>Luồng mượn sách P2: đăng ký → duyệt/từ chối → lấy sách → gia hạn/hủy → trả + phạt.</summary>
[ApiController]
[Route("api/loans")]
[Authorize]
public class LoansController(AppDbContext db, LoanService loans) : ControllerBase
{
    private int CurrentId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsStaff => User.IsInRole(Roles.Librarian) || User.IsInRole(Roles.Admin);

    private static IActionResult Err(ControllerBase c, string code, string message, int status = 400)
        => c.StatusCode(status, new ErrorResponse(code, message));

    private async Task<List<LoanDto>> ToDtosAsync(List<Loan> items, CancellationToken ct = default)
    {
        var fines = await loans.FinesByLoanAsync(items.Select(l => l.Id), ct);
        return items.Select(l => loans.ToDto(l, fines.TryGetValue(l.Id, out var f) ? f : null)).ToList();
    }

    // ---------------- Student ----------------

    [HttpGet("eligibility")]
    public async Task<IActionResult> Eligibility([FromQuery] int bookId, CancellationToken ct)
    {
        if (bookId <= 0) return Err(this, "VALIDATION_ERROR", "Thiếu mã đầu sách.");
        if (IsStaff)
        {
            // Nhân viên xem thử điều kiện của chính mình không có ý nghĩa — trả về thông tin trung lập.
            return Ok(new EligibilityDto(false,
                new List<EligibilityCheckDto> { new("STAFF", "Cách đăng ký mượn dành cho sinh viên", false, "Tài khoản nhân viên không đăng ký mượn sách.") },
                0, 5, false, false, 0, null));
        }
        return Ok(await loans.CheckEligibilityAsync(CurrentId(), bookId, ct));
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterLoanRequest req, CancellationToken ct)
    {
        if (IsStaff) return Err(this, "FORBIDDEN", "Tài khoản nhân viên không đăng ký mượn sách. Hãy dùng tài khoản sinh viên.", 403);
        var book = await db.Books.FindAsync(new object[] { req.BookId }, ct);
        if (book == null || !book.IsActive) return Err(this, "NOT_FOUND", "Không tìm thấy đầu sách.", 404);

        await loans.ExpireOverduePickupsAsync(ct);
        var elig = await loans.CheckEligibilityAsync(CurrentId(), req.BookId, ct);
        if (!elig.Eligible)
        {
            var first = elig.Checks.FirstOrDefault(c => !c.Passed);
            return Err(this, "NOT_ELIGIBLE", first?.Detail ?? "Bạn chưa đủ điều kiện mượn sách này.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = new Loan
        {
            LoanCode = await loans.NextLoanCodeAsync(ct),
            StudentId = CurrentId(),
            BookId = req.BookId,
            BookCopyId = null, // Chưa gán bản sao — chỉ gán khi duyệt.
            RegistrationDate = DateTime.UtcNow,
            Status = LoanStatuses.PendingApproval,
            Note = req.Note,
        };
        db.Loans.Add(loan);
        LoanService.AddAudit(db, CurrentId(), "LoanRegistered", "Loan", null, $"Sinh viên đăng ký mượn {loan.LoanCode} — {book.Title}.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var created = await loans.LoadLoanAsync(loan.Id, ct);
        return StatusCode(201, loans.ToDto(created!));
    }

    [HttpGet("my")]
    public async Task<IActionResult> MyLoans([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        await loans.ExpireOverduePickupsAsync(ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = loans.QueryAll().Where(l => l.StudentId == CurrentId());
        if (!string.IsNullOrWhiteSpace(status))
        {
            var s = status.Trim();
            if (s.Equals("Overdue", StringComparison.OrdinalIgnoreCase))
            {
                var today = LoanService.VnToday();
                // "Overdue" suy diễn: Borrowed/Overdue lưu trữ + hạn trả trước hôm nay; hoặc đã Returned mà có phạt.
                q = q.Where(l => (l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue)
                    && l.DueDate != null && l.DueDate < DateTime.UtcNow);
            }
            else if (s.Equals("Active", StringComparison.OrdinalIgnoreCase))
            {
                q = q.Where(l => l.Status == LoanStatuses.PendingApproval || l.Status == LoanStatuses.ApprovedWaitingPickup
                    || l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue);
            }
            else
            {
                q = q.Where(l => l.Status == s);
            }
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(l => l.RegistrationDate).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<LoanDto>(await ToDtosAsync(items, ct), total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpGet("my/{id:int}")]
    public async Task<IActionResult> MyLoan(int id, CancellationToken ct)
    {
        await loans.ExpireOverduePickupsAsync(ct);
        var loan = await loans.LoadLoanAsync(id, ct);
        if (loan == null || loan.StudentId != CurrentId()) return Err(this, "NOT_FOUND", "Không tìm thấy phiếu mượn.", 404);
        var fines = await loans.FinesByLoanAsync(new[] { id }, ct);
        return Ok(loans.ToDto(loan, fines.TryGetValue(id, out var f) ? f : null));
    }

    [HttpPost("my/{id:int}/cancel")]
    public async Task<IActionResult> CancelMine(int id, CancellationToken ct)
    {
        await loans.ExpireOverduePickupsAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await loans.LoadLoanAsync(id, ct);
        if (loan == null || loan.StudentId != CurrentId())
        {
            await tx.RollbackAsync(ct);
            return Err(this, "NOT_FOUND", "Không tìm thấy phiếu mượn.", 404);
        }
        var st = LoanService.Normalize(loan.Status);
        if (st != LoanStatuses.PendingApproval && st != LoanStatuses.ApprovedWaitingPickup)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "INVALID_STATE", "Chỉ hủy được phiếu ở trạng thái chờ duyệt hoặc chờ lấy sách.");
        }
        var wasApproved = st == LoanStatuses.ApprovedWaitingPickup;
        loan.Status = LoanStatuses.Cancelled;
        loan.Reason = "Sinh viên hủy đăng ký mượn.";
        if (wasApproved && loan.BookCopyId != null)
        {
            //q bosung
            var copy2 = await db.BookCopies.FindAsync(new object[] { loan.BookCopyId.Value }, ct);
            if (copy2 != null && copy2.Status == CopyStatuses.Reserved)
            {
                var bid = copy2.BookId;
                await loans.AssignCopyToNextWaitingAsync(bid, copy2, CurrentId(), ct);
            }
        }
        LoanService.AddAudit(db, CurrentId(), "LoanCancelled", "Loan", loan.Id, $"Sinh viên hủy phiếu {loan.LoanCode}.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(loans.ToDto(loan));
    }

    [HttpPost("my/{id:int}/renew")]
    public async Task<IActionResult> RenewMine(int id, CancellationToken ct)
    {
        await loans.ExpireOverduePickupsAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await loans.LoadLoanAsync(id, ct);
        if (loan == null || loan.StudentId != CurrentId())
        {
            await tx.RollbackAsync(ct);
            return Err(this, "NOT_FOUND", "Không tìm thấy phiếu mượn.", 404);
        }
        var rule = await loans.GetRuleAsync(ct);
        var st = LoanService.Normalize(loan.Status);
        var today = LoanService.VnToday();
        if (st != LoanStatuses.Borrowed)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "INVALID_STATE", "Chỉ gia hạn được phiếu đang mượn (Borrowed).");
        }
        if (LoanService.IsOverdueLoan(loan, today))
        {
            await tx.RollbackAsync(ct);
            return Err(this, "ALREADY_OVERDUE", "Phiếu đã quá hạn — không gia hạn được. Vui lòng trả sách tại thư viện.");
        }
        if (loan.RenewalCount >= rule.MaxRenewals)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "RENEWAL_LIMIT", $"Phiếu đã gia hạn tối đa {rule.MaxRenewals} lần.");
        }
        if (rule.BlockOnUnpaidFine && await loans.UnpaidFineTotalAsync(loan.StudentId, ct) > 0)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "UNPAID_FINE", "Bạn còn phạt chưa đóng — không gia hạn được.");
        }
        if (rule.BlockOnOverdue && await loans.HasOverdueAsync(loan.StudentId, ct))
        {
            await tx.RollbackAsync(ct);
            return Err(this, "HAS_OVERDUE", "Bạn đang có sách quá hạn khác — xử lý trả sách trước khi gia hạn.");
        }
        // Chặn gia hạn nếu có người đặt trước đầu sách này (dữ liệu reservation nếu có).
        var bookId = loan.BookId ?? loan.BookCopy?.BookId;
        if (bookId != null && await db.Reservations.AnyAsync(r => r.BookId == bookId.Value && (r.Status == ReservationStatuses.Waiting || r.Status == ReservationStatuses.ReadyForPickup) && r.StudentId != loan.StudentId, ct))
        {
            await tx.RollbackAsync(ct);
            return Err(this, "RESERVATION_EXISTS", "Có bạn đọc đang đặt trước đầu sách này — không gia hạn được.");
        }
        var oldDue = loan.DueDate;
        loan.DueDate = (oldDue ?? DateTime.UtcNow).AddDays(rule.RenewalDays);
        loan.RenewalCount++;
        LoanService.AddNotification(db, loan.StudentId, "LoanRenewed", "Gia hạn mượn sách thành công",
            $"Phiếu {loan.LoanCode} đã gia hạn thêm {rule.RenewalDays} ngày. Hạn trả mới: {loan.DueDate:dd/MM/yyyy}.", "Loan", loan.Id);
        LoanService.AddAudit(db, CurrentId(), "LoanRenewed", "Loan", loan.Id, $"Gia hạn {loan.LoanCode}: hạn trả {oldDue:dd/MM/yyyy} → {loan.DueDate:dd/MM/yyyy}.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(loans.ToDto(loan));
    }

    // ---------------- Staff ----------------

    [HttpGet]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> StaffList(
        [FromQuery] string? status, [FromQuery] string? keyword,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] bool? overdueOnly,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        await loans.ExpireOverduePickupsAsync(ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = loans.QueryAll().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            var s = status.Trim();
            if (s.Equals("Overdue", StringComparison.OrdinalIgnoreCase))
                q = q.Where(l => (l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue) && l.DueDate != null && l.DueDate < DateTime.UtcNow);
            else if (s.Equals("Active", StringComparison.OrdinalIgnoreCase))
                q = q.Where(l => l.Status == LoanStatuses.PendingApproval || l.Status == LoanStatuses.ApprovedWaitingPickup || l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue);
            else
                q = q.Where(l => l.Status == s);
        }
        if (overdueOnly == true)
            q = q.Where(l => (l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue) && l.DueDate != null && l.DueDate < DateTime.UtcNow);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim().ToLower();
            q = q.Where(l => l.LoanCode.ToLower().Contains(k)
                || (l.Student != null && (l.Student.Username.ToLower().Contains(k) || l.Student.FullName.ToLower().Contains(k)))
                || (l.Book != null && l.Book.Title.ToLower().Contains(k))
                || (l.BookCopy != null && l.BookCopy.Book != null && l.BookCopy.Book.Title.ToLower().Contains(k))
                || (l.BookCopy != null && l.BookCopy.CopyCode.ToLower().Contains(k)));
        }
        if (from.HasValue) q = q.Where(l => l.RegistrationDate >= from.Value);
        if (to.HasValue) q = q.Where(l => l.RegistrationDate <= to.Value.AddDays(1).AddSeconds(-1));
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(l => l.RegistrationDate).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<LoanDto>(await ToDtosAsync(items, ct), total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> StaffGet(int id, CancellationToken ct)
    {
        await loans.ExpireOverduePickupsAsync(ct);
        var loan = await loans.LoadLoanAsync(id, ct);
        if (loan == null) return Err(this, "NOT_FOUND", "Không tìm thấy phiếu mượn.", 404);
        var fines = await loans.FinesByLoanAsync(new[] { id }, ct);
        return Ok(loans.ToDto(loan, fines.TryGetValue(id, out var f) ? f : null));
    }

    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        await loans.ExpireOverduePickupsAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var loan = await loans.LoadLoanAsync(id, ct);
        if (loan == null) { await tx.RollbackAsync(ct); return Err(this, "NOT_FOUND", "Không tìm thấy phiếu mượn.", 404); }
        if (LoanService.Normalize(loan.Status) != LoanStatuses.PendingApproval)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "INVALID_STATE", "Chỉ duyệt được phiếu ở trạng thái chờ duyệt (PendingApproval).");
        }
        var bookId = loan.BookId ?? loan.BookCopy?.BookId;
        if (bookId == null) { await tx.RollbackAsync(ct); return Err(this, "VALIDATION_ERROR", "Phiếu thiếu thông tin đầu sách."); }

        var elig = await loans.CheckEligibilityAsync(loan.StudentId, bookId.Value, ct);
        // Khi duyệt, không kiểm "còn bản sao trống" bằng Available thuần túy nữa — bước gán dưới đây sẽ xác nhận.
        var blocking = elig.Checks.FirstOrDefault(c => !c.Passed && c.Code != "NO_DUPLICATE_TITLE" && c.Code != "HAS_AVAILABLE_COPY");
        if (!elig.Eligible && blocking != null)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "NOT_ELIGIBLE", blocking.Detail ?? "Sinh viên không còn đủ điều kiện mượn.");
        }
        // Chặn trùng: sinh viên đã có phiếu khác cho cùng đầu sách (ngoài phiếu này).
        bool dupOther = await db.Loans.AnyAsync(l => l.Id != loan.Id && l.StudentId == loan.StudentId
            && (l.Status == LoanStatuses.PendingApproval || l.Status == LoanStatuses.ApprovedWaitingPickup || l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue)
            && (l.BookId == bookId.Value || (l.BookId == null && l.BookCopyId != null && db.BookCopies.Any(c => c.Id == l.BookCopyId && c.BookId == bookId.Value))), ct);
        if (dupOther)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "DUPLICATE_TITLE", "Sinh viên đã có phiếu khác cho đầu sách này.");
        }

        // P3 FIFO: nếu có hàng đặt trước của bạn đọc KHÁC, không duyệt mượn thường — bản sao trống thuộc về người đặt trước đầu tiên.
        if (await loans.HasOtherActiveReservationAsync(bookId.Value, loan.StudentId, ct))
        {
            await tx.RollbackAsync(ct);
            return Err(this, "RESERVATION_QUEUE_PRIORITY", "Đầu sách đang có lượt đặt trước đang chờ. Bản sao trống phải ưu tiên cho người đặt trước đầu tiên (FIFO) — hãy xử lý ở mục Đặt trước.");
        }
        if (await db.Reservations.AnyAsync(r => r.BookId == bookId.Value && r.StudentId == loan.StudentId && r.Status == ReservationStatuses.ReadyForPickup, ct))
        {
            await tx.RollbackAsync(ct);
            return Err(this, "ALREADY_RESERVED_READY", "Sinh viên đã có lượt đặt trước đang chờ lấy sách cho đầu sách này. Hãy dùng chức năng lấy sách từ đặt trước.");
        }
        var rule = await loans.GetRuleAsync(ct);
        // Gán bản sao: conditional update chống hai thủ thư cùng gán bản sao cuối cùng.
        var copy = await db.BookCopies
            .Where(c => c.BookId == bookId.Value && c.Status == CopyStatuses.Available)
            .OrderBy(c => c.Id).FirstOrDefaultAsync(ct);
        if (copy == null)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "NO_AVAILABLE_COPY", "Không còn bản sao trống để gán. Hãy từ chối hoặc chờ sách trả về.");
        }
        var rows = await db.BookCopies
            .Where(c => c.Id == copy.Id && c.Status == CopyStatuses.Available)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CopyStatuses.Reserved), ct);
        if (rows == 0)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "COPY_CONFLICT", "Bản sao vừa được gán cho phiếu khác. Vui lòng thử duyệt lại.");
        }

        loan.BookId = bookId.Value;
        loan.BookCopyId = copy.Id;
        loan.Status = LoanStatuses.ApprovedWaitingPickup;
        loan.ApprovedDate = DateTime.UtcNow;
        loan.ApprovedById = CurrentId();
        loan.PickupDeadline = DateTime.UtcNow.AddHours(rule.PickupWindowHours);
        LoanService.AddNotification(db, loan.StudentId, "LoanApproved", "Đăng ký mượn đã được duyệt",
            $"Phiếu {loan.LoanCode} — “{loan.Book?.Title}” đã được duyệt. Vui lòng đến lấy sách tại quầy trước {loan.PickupDeadline:dd/MM/yyyy HH:mm}. Bản sao: {copy.CopyCode}.", "Loan", loan.Id);
        LoanService.AddAudit(db, CurrentId(), "LoanApproved", "Loan", loan.Id, $"Duyệt {loan.LoanCode}, gán bản sao {copy.CopyCode}, hạn lấy {loan.PickupDeadline:dd/MM/yyyy HH:mm}.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var created = await loans.LoadLoanAsync(loan.Id, ct);
        return Ok(loans.ToDto(created!));
    }

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> Reject(int id, RejectLoanRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Reason)) return Err(this, "VALIDATION_ERROR", "Lý do từ chối là bắt buộc.");
        await loans.ExpireOverduePickupsAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await loans.LoadLoanAsync(id, ct);
        if (loan == null) { await tx.RollbackAsync(ct); return Err(this, "NOT_FOUND", "Không tìm thấy phiếu mượn.", 404); }
        var st = LoanService.Normalize(loan.Status);
        if (st != LoanStatuses.PendingApproval && st != LoanStatuses.ApprovedWaitingPickup)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "INVALID_STATE", "Chỉ từ chối được phiếu chờ duyệt hoặc chờ lấy sách.");
        }
        if (st == LoanStatuses.ApprovedWaitingPickup && loan.BookCopyId != null)
        {
            var copy2 = await db.BookCopies.FindAsync(new object[] { loan.BookCopyId.Value }, ct);
            if (copy2 != null && copy2.Status == CopyStatuses.Reserved)
                await loans.AssignCopyToNextWaitingAsync(copy2.BookId, copy2, CurrentId(), ct);
        }
        loan.Status = LoanStatuses.Rejected;
        loan.Reason = req.Reason.Trim();
        LoanService.AddNotification(db, loan.StudentId, "LoanRejected", "Đăng ký mượn bị từ chối",
            $"Phiếu {loan.LoanCode} đã bị từ chối. Lý do: {loan.Reason}", "Loan", loan.Id);
        LoanService.AddAudit(db, CurrentId(), "LoanRejected", "Loan", loan.Id, $"Từ chối {loan.LoanCode}: {loan.Reason}");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(loans.ToDto(loan));
    }

    [HttpPost("{id:int}/pickup")]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> Pickup(int id, CancellationToken ct)
    {
        await loans.ExpireOverduePickupsAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await loans.LoadLoanAsync(id, ct);
        if (loan == null) { await tx.RollbackAsync(ct); return Err(this, "NOT_FOUND", "Không tìm thấy phiếu mượn.", 404); }
        if (LoanService.Normalize(loan.Status) != LoanStatuses.ApprovedWaitingPickup)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "INVALID_STATE", "Chỉ xác nhận lấy sách cho phiếu ở trạng thái chờ lấy (ApprovedWaitingPickup).");
        }
        if (loan.BookCopyId == null)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "VALIDATION_ERROR", "Phiếu chưa được gán bản sao.");
        }
        var copy = await db.BookCopies.FindAsync(new object[] { loan.BookCopyId.Value }, ct);
        if (copy == null || copy.Status != CopyStatuses.Reserved)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "COPY_NOT_RESERVED", "Bản sao không còn ở trạng thái đã đặt trước (Reserved).");
        }
        var rule = await loans.GetRuleAsync(ct);
        var now = DateTime.UtcNow;
        loan.Status = LoanStatuses.Borrowed;
        loan.BorrowDate = now;
        loan.DueDate = now.AddDays(rule.LoanDays);
        copy.Status = CopyStatuses.Borrowed;
        LoanService.AddNotification(db, loan.StudentId, "LoanPickedUp", "Xác nhận đã lấy sách",
            $"Bạn đã lấy sách cho phiếu {loan.LoanCode}. Hạn trả: {loan.DueDate:dd/MM/yyyy}.", "Loan", loan.Id);
        LoanService.AddAudit(db, CurrentId(), "LoanPickup", "Loan", loan.Id, $"Lấy sách {loan.LoanCode}, bản sao {copy.CopyCode}, hạn trả {loan.DueDate:dd/MM/yyyy}.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(loans.ToDto(loan));
    }

    [HttpPost("return")]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> Return(ReturnLoanRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.LoanCode) && string.IsNullOrWhiteSpace(req.CopyCode))
            return Err(this, "VALIDATION_ERROR", "Hãy nhập mã phiếu mượn hoặc mã bản sao.");
        await loans.ExpireOverduePickupsAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        Loan? loan = null;
        if (!string.IsNullOrWhiteSpace(req.LoanCode))
            loan = await loans.LoadLoanByCodeAsync(req.LoanCode.Trim(), ct);
        else
        {
            var copyCode = req.CopyCode!.Trim();
            var foundCopy = await db.BookCopies.FirstOrDefaultAsync(c => c.CopyCode == copyCode, ct);
            if (foundCopy == null) { await tx.RollbackAsync(ct); return Err(this, "NOT_FOUND", "Không tìm thấy bản sao với mã đã nhập.", 404); }
            loan = await loans.QueryAll().FirstOrDefaultAsync(l => l.BookCopyId == foundCopy.Id
                && (l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue), ct);
            if (loan == null) { await tx.RollbackAsync(ct); return Err(this, "NOT_FOUND", "Bản sao này không có phiếu mượn đang hoạt động.", 404); }
        }
        if (loan == null) { await tx.RollbackAsync(ct); return Err(this, "NOT_FOUND", "Không tìm thấy phiếu mượn với mã đã nhập.", 404); }

        var st = LoanService.Normalize(loan.Status);
        if (st == LoanStatuses.Returned)
        {
            await tx.RollbackAsync(ct);
            var fines = await loans.FinesByLoanAsync(new[] { loan.Id }, ct);
            return Err(this, "ALREADY_RETURNED", "Phiếu này đã được trả trước đó. Không tạo phạt trùng.");
        }
        if (st != LoanStatuses.Borrowed)
        {
            await tx.RollbackAsync(ct);
            return Err(this, "INVALID_STATE", "Chỉ xử lý trả cho phiếu đang mượn (Borrowed).");
        }

        var rule = await loans.GetRuleAsync(ct);
        var now = DateTime.UtcNow;
        int overdueDays = LoanService.OverdueDaysCalc(loan.DueDate, now);
        decimal amount = overdueDays * rule.DailyFine;

        // P4 kết quả trả: Normal | Damaged | Lost (mặc định suy từ Condition cũ để tương thích P3)
        string outcome = (req.Outcome ?? "").Trim();
        if (string.IsNullOrWhiteSpace(outcome) && !string.IsNullOrWhiteSpace(req.Condition))
        {
            if (req.Condition.Contains("mất", StringComparison.OrdinalIgnoreCase)) outcome = "Lost";
            else if (req.Condition.Contains("hư", StringComparison.OrdinalIgnoreCase) || req.Condition.Contains("sửa", StringComparison.OrdinalIgnoreCase)) outcome = "Damaged";
            else outcome = "Normal";
        }
        if (string.IsNullOrWhiteSpace(outcome)) outcome = "Normal";
        if (outcome is not ("Normal" or "Damaged" or "Lost"))
        { await tx.RollbackAsync(ct); return Err(this, "VALIDATION_ERROR", "Kết quả trả sách phải là Normal, Damaged hoặc Lost."); }
        if (req.CompensationAmount.HasValue && req.CompensationAmount.Value < 0)
        { await tx.RollbackAsync(ct); return Err(this, "VALIDATION_ERROR", "Số tiền bồi thường không được âm."); }

        BookCopy? copy = loan.BookCopyId != null
            ? await db.BookCopies.FindAsync(new object[] { loan.BookCopyId.Value }, ct) : null;
        var book = loan.BookId != null ? await db.Books.FindAsync(new object[] { loan.BookId.Value }, ct)
            : copy != null ? await db.Books.FindAsync(new object[] { copy.BookId }, ct) : null;
        decimal compensation = req.CompensationAmount ?? (outcome == "Normal" ? 0 : (book?.ReplacementPrice ?? 0));
        if (outcome != "Normal" && compensation <= 0)
        { await tx.RollbackAsync(ct); return Err(this, "VALIDATION_ERROR", "Hãy nhập số tiền bồi thường (VNĐ) cho sách mất/hư, hoặc đặt Giá thay thế trên đầu sách trước."); }

        Fine? fine = null;
        if (outcome == "Lost")
        {
            loan.Status = LoanStatuses.Lost;
            loan.ReturnDate = now;
            loan.Reason = string.IsNullOrWhiteSpace(req.Note) ? "Báo mất sách khi xử lý trả/mất" : req.Note.Trim();
            if (copy != null) { copy.Status = CopyStatuses.Lost; if (!string.IsNullOrWhiteSpace(req.Condition)) copy.Condition = req.Condition.Trim(); else copy.Condition = "Mất sách"; }
            // phạt quá hạn (nếu có) tách riêng khỏi bồi thường mất
            if (overdueDays > 0)
            {
                db.Fines.Add(new Fine { LoanId = loan.Id, StudentId = loan.StudentId, ChargeType = FineChargeTypes.Overdue, OverdueDays = overdueDays, DailyRate = rule.DailyFine, Amount = amount, Reason = $"Trả quá hạn {overdueDays} ngày ({overdueDays} × {rule.DailyFine:N0}đ)", Status = FineStatuses.Unpaid, CreatedAt = now, Note = req.Note });
            }
            fine = new Fine { LoanId = loan.Id, StudentId = loan.StudentId, ChargeType = FineChargeTypes.LostBook, OverdueDays = 0, DailyRate = 0, Amount = compensation, Reason = $"Mất sách — bồi thường {compensation:N0}đ", Status = FineStatuses.Unpaid, CreatedAt = now, Note = req.Note };
            db.Fines.Add(fine);
            LoanService.AddNotification(db, loan.StudentId, "BookLost", "Đã ghi nhận mất sách",
                $"Phiếu {loan.LoanCode}: sách được ghi nhận đã mất. Tiền bồi thường: {compensation:N0}đ (chưa đóng).{(overdueDays > 0 ? $" Phạt quá hạn thêm {amount:N0}đ." : "")} Vui lòng liên hệ quầy thư viện.", "Loan", loan.Id);
            LoanService.AddAudit(db, CurrentId(), "BookLost", "Loan", loan.Id, $"Báo mất {loan.LoanCode}, bản sao {copy?.CopyCode}: bồi thường {compensation:N0}đ, phạt quá hạn {amount:N0}đ.");
        }
        else
        {
            loan.Status = LoanStatuses.Returned;
            loan.ReturnDate = now;
            bool damaged = outcome == "Damaged";
            if (copy != null)
            {
                if (damaged) { copy.Status = CopyStatuses.Damaged; }
                else { copy.Status = CopyStatuses.Available; await loans.AssignCopyToNextWaitingAsync(copy.BookId, copy, CurrentId(), ct); }
                if (!string.IsNullOrWhiteSpace(req.Condition)) copy.Condition = req.Condition.Trim(); else if (damaged) copy.Condition = "Hư hỏng khi trả";
            }
            if (overdueDays > 0)
            {
                fine = new Fine { LoanId = loan.Id, StudentId = loan.StudentId, ChargeType = FineChargeTypes.Overdue, OverdueDays = overdueDays, DailyRate = rule.DailyFine, Amount = amount, Reason = $"Trả quá hạn {overdueDays} ngày ({overdueDays} × {rule.DailyFine:N0}đ)", Status = FineStatuses.Unpaid, CreatedAt = now, Note = req.Note };
                db.Fines.Add(fine);
            }
            if (damaged && compensation > 0)
            {
                var comp = new Fine { LoanId = loan.Id, StudentId = loan.StudentId, ChargeType = FineChargeTypes.DamagedBook, OverdueDays = 0, DailyRate = 0, Amount = compensation, Reason = $"Hư hỏng sách — bồi thường/sửa chữa {compensation:N0}đ", Status = FineStatuses.Unpaid, CreatedAt = now, Note = req.Note };
                db.Fines.Add(comp);
                fine ??= comp;
            }
            LoanService.AddNotification(db, loan.StudentId,
                damaged ? "BookDamaged" : (overdueDays > 0 ? "LoanReturnedWithFine" : "LoanReturned"),
                damaged ? "Đã trả sách — sách hư hỏng" : (overdueDays > 0 ? "Đã trả sách — phát sinh phạt quá hạn" : "Đã trả sách"),
                damaged
                    ? $"Phiếu {loan.LoanCode} đã được trả trong tình trạng hư hỏng.{(compensation > 0 ? $" Tiền bồi thường/sửa chữa: {compensation:N0}đ (chưa đóng)." : "")}{(overdueDays > 0 ? $" Phạt quá hạn: {amount:N0}đ." : "")}"
                    : overdueDays > 0 ? $"Phiếu {loan.LoanCode} đã được trả quá hạn {overdueDays} ngày. Số phạt: {amount:N0}đ. Vui lòng đóng tại quầy thư viện." : $"Phiếu {loan.LoanCode} đã được trả đúng hạn. Cảm ơn bạn!", "Loan", loan.Id);
            LoanService.AddAudit(db, CurrentId(), damaged ? "BookDamaged" : "LoanReturned", "Loan", loan.Id,
                damaged ? $"Trả hư hỏng {loan.LoanCode}: quá hạn {overdueDays} ngày ({amount:N0}đ), bồi thường {compensation:N0}đ." : $"Trả {loan.LoanCode}: quá hạn {overdueDays} ngày, phạt {amount:N0}đ{(string.IsNullOrWhiteSpace(req.Note) ? "" : ", ghi chú: " + req.Note)}.");
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var dto = loans.ToDto(loan, fine);
        string msg = outcome == "Lost" ? $"Đã báo mất sách. Tiền bồi thường {compensation:N0}đ (chưa đóng).{(overdueDays > 0 ? $" Phạt quá hạn {overdueDays} ngày = {amount:N0}đ." : "")}"
            : outcome == "Damaged" ? $"Đã ghi nhận trả sách hư hỏng.{(compensation > 0 ? $" Bồi thường {compensation:N0}đ (chưa đóng)." : "")}{(overdueDays > 0 ? $" Phạt quá hạn {overdueDays} ngày = {amount:N0}đ." : "")}"
            : overdueDays > 0 ? $"Đã trả sách. Phạt quá hạn {overdueDays} ngày = {amount:N0}đ (chưa đóng)." : "Đã trả sách đúng hạn, không phát sinh phạt.";
        return Ok(new ReturnResultDto(dto, overdueDays, rule.DailyFine, amount + (outcome == "Normal" ? 0 : compensation), fine?.Id, msg));
    }

    // P4: đánh dấu mất/hư trực tiếp từ phiếu đang mượn (không qua luồng trả thường)
    [HttpPost("{id:int}/mark-lost")]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> MarkLost(int id, MarkLostRequest req, CancellationToken ct)
        => await MarkLostDamaged(id, "Lost", req.CompensationAmount, req.Reason, null, ct);

    [HttpPost("{id:int}/mark-damaged")]
    [Authorize(Roles = "Librarian,Admin")]
    public async Task<IActionResult> MarkDamaged(int id, MarkDamagedRequest req, CancellationToken ct)
        => await MarkLostDamaged(id, "Damaged", req.CompensationAmount, req.Reason, req.Condition, ct);

    private async Task<IActionResult> MarkLostDamaged(int id, string outcome, decimal? compensationAmount, string? reason, string? condition, CancellationToken ct)
    {
        await loans.ExpireOverduePickupsAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await loans.LoadLoanAsync(id, ct);
        if (loan == null) { await tx.RollbackAsync(ct); return Err(this, "NOT_FOUND", "Không tìm thấy phiếu mượn.", 404); }
        if (LoanService.Normalize(loan.Status) != LoanStatuses.Borrowed)
        { await tx.RollbackAsync(ct); return Err(this, "INVALID_STATE", "Chỉ đánh dấu mất/hư cho phiếu đang mượn (Borrowed)."); }
        var copy = loan.BookCopyId != null ? await db.BookCopies.FindAsync(new object[] { loan.BookCopyId.Value }, ct) : null;
        var book = loan.BookId != null ? await db.Books.FindAsync(new object[] { loan.BookId.Value }, ct) : copy != null ? await db.Books.FindAsync(new object[] { copy.BookId }, ct) : null;
        decimal compensation = compensationAmount ?? (book?.ReplacementPrice ?? 0);
        if (compensation <= 0) { await tx.RollbackAsync(ct); return Err(this, "VALIDATION_ERROR", "Hãy nhập số tiền bồi thường (VNĐ) hoặc đặt Giá thay thế trên đầu sách trước."); }
        if (compensationAmount.HasValue && compensationAmount.Value < 0) { await tx.RollbackAsync(ct); return Err(this, "VALIDATION_ERROR", "Số tiền bồi thường không được âm."); }
        var now = DateTime.UtcNow;
        if (outcome == "Lost")
        {
            loan.Status = LoanStatuses.Lost; loan.ReturnDate = now;
            loan.Reason = string.IsNullOrWhiteSpace(reason) ? "Báo mất sách" : reason.Trim();
            if (copy != null) { copy.Status = CopyStatuses.Lost; copy.Condition = string.IsNullOrWhiteSpace(condition) ? "Mất sách" : condition.Trim(); }
            db.Fines.Add(new Fine { LoanId = loan.Id, StudentId = loan.StudentId, ChargeType = FineChargeTypes.LostBook, OverdueDays = 0, DailyRate = 0, Amount = compensation, Reason = $"Mất sách — bồi thường {compensation:N0}đ", Status = FineStatuses.Unpaid, CreatedAt = now, Note = reason });
            LoanService.AddNotification(db, loan.StudentId, "BookLost", "Đã ghi nhận mất sách", $"Phiếu {loan.LoanCode} được ghi nhận mất sách. Tiền bồi thường: {compensation:N0}đ (chưa đóng).", "Loan", loan.Id);
            LoanService.AddAudit(db, CurrentId(), "BookLost", "Loan", loan.Id, $"Báo mất {loan.LoanCode} từ chi tiết phiếu: bồi thường {compensation:N0}đ.");
        }
        else
        {
            loan.Status = LoanStatuses.Returned; loan.ReturnDate = now;
            if (copy != null) { copy.Status = CopyStatuses.Damaged; copy.Condition = string.IsNullOrWhiteSpace(condition) ? "Hư hỏng" : condition.Trim(); }
            db.Fines.Add(new Fine { LoanId = loan.Id, StudentId = loan.StudentId, ChargeType = FineChargeTypes.DamagedBook, OverdueDays = 0, DailyRate = 0, Amount = compensation, Reason = $"Hư hỏng sách — bồi thường/sửa chữa {compensation:N0}đ", Status = FineStatuses.Unpaid, CreatedAt = now, Note = reason });
            LoanService.AddNotification(db, loan.StudentId, "BookDamaged", "Đã ghi nhận sách hư hỏng", $"Phiếu {loan.LoanCode} được ghi nhận trả sách hư hỏng. Tiền bồi thường/sửa chữa: {compensation:N0}đ (chưa đóng).", "Loan", loan.Id);
            LoanService.AddAudit(db, CurrentId(), "BookDamaged", "Loan", loan.Id, $"Báo hư hỏng {loan.LoanCode}: bồi thường {compensation:N0}đ.");
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var fines = await loans.FinesByLoanAsync(new[] { loan.Id }, ct);
        return Ok(loans.ToDto(loan, fines.TryGetValue(loan.Id, out var f) ? f : null));
    }
}
