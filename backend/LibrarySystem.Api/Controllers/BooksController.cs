using System.Security.Claims;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var result = await db.Categories
            .Where(c => c.IsActive)
            .Include(c => c.Books).ThenInclude(b => b.Copies)
            .OrderBy(c => c.DisplayOrder)
            .Select(c => new CategoryDto(
                c.Id, c.Name, c.Slug, c.Description, c.DisplayOrder,
                c.Books.Count(b => b.IsActive),
                c.Books.Where(b => b.IsActive).SelectMany(b => b.Copies).Count()))
            .ToListAsync();
        return Ok(result);
    }
}

[ApiController]
[Route("api/books")]
[Authorize]
public class BooksController(AppDbContext db) : ControllerBase
{
    private static IActionResult Err(ControllerBase c, string code, string message, int status = 400)
        => c.StatusCode(status, new ErrorResponse(code, message));

    private static BookListDto ToListDto(Book b, string? categoryName, int waitingRes = 0, int readyRes = 0) => new(
        b.Id, b.Title, b.Author, b.Isbn, b.CategoryId, categoryName, b.Publisher,
        b.PublicationYear, b.Language, b.PageCount, b.CoverColor, b.ShelfLocation,
        b.Copies.Count, b.Copies.Count(c => c.Status == CopyStatuses.Available),
        b.Copies.Any(c => c.Status == CopyStatuses.Available),
        waitingRes + readyRes, waitingRes, readyRes, b.ReplacementPrice);

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? keyword, [FromQuery] int? categoryId, [FromQuery] string? language,
        [FromQuery] string? availability, [FromQuery] int? year,
        [FromQuery] string? sort = "title", [FromQuery] int page = 1, [FromQuery] int pageSize = 12)
    {
        if (page < 1) page = 1;
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = db.Books.Where(b => b.IsActive).Include(b => b.Category).Include(b => b.Copies).AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim().ToLower();
            q = q.Where(b => b.Title.ToLower().Contains(k) || b.Author.ToLower().Contains(k) || b.Isbn.Contains(keyword));
        }
        if (categoryId.HasValue) q = q.Where(b => b.CategoryId == categoryId.Value);
        if (!string.IsNullOrWhiteSpace(language)) q = q.Where(b => b.Language == language);
        if (year.HasValue) q = q.Where(b => b.PublicationYear == year.Value);
        if (availability == "available") q = q.Where(b => b.Copies.Any(c => c.Status == CopyStatuses.Available));
        if (availability == "unavailable") q = q.Where(b => !b.Copies.Any(c => c.Status == CopyStatuses.Available));

        q = sort?.ToLowerInvariant() switch
        {
            "title_desc" => q.OrderByDescending(b => b.Title),
            "year_desc" => q.OrderByDescending(b => b.PublicationYear),
            "year_asc" => q.OrderBy(b => b.PublicationYear),
            "author" => q.OrderBy(b => b.Author),
            _ => q.OrderBy(b => b.Title),
        };

        int total = await q.CountAsync();
        var items = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var resCounts = await db.Reservations
            .Where(r => r.Status == ReservationStatuses.Waiting || r.Status == ReservationStatuses.ReadyForPickup)
            .GroupBy(r => new { r.BookId, r.Status })
            .Select(g => new { g.Key.BookId, g.Key.Status, Count = g.Count() }).ToListAsync();
        int ResCount(int bid, string st) => resCounts.Where(x => x.BookId == bid && x.Status == st).Sum(x => x.Count);
        return Ok(new PagedResult<BookListDto>(
            items.Select(b => ToListDto(b, b.Category?.Name, ResCount(b.Id, ReservationStatuses.Waiting), ResCount(b.Id, ReservationStatuses.ReadyForPickup))).ToList(),
            total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [AllowAnonymous]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        var book = await db.Books.Include(x => x.Category).Include(x => x.Copies)
            .FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (book == null) return Err(this, "NOT_FOUND", "Không tìm thấy đầu sách.", 404);
        int waitingRes = await db.Reservations.CountAsync(r => r.BookId == id && r.Status == ReservationStatuses.Waiting);
        int readyRes = await db.Reservations.CountAsync(r => r.BookId == id && r.Status == ReservationStatuses.ReadyForPickup);
        return Ok(new BookDetailDto(
            book.Id, book.Title, book.Author, book.Isbn, book.CategoryId, book.Category?.Name,
            book.Publisher, book.PublicationYear, book.Language, book.PageCount, book.Description,
            book.CoverColor, book.ShelfLocation, book.Copies.Count,
            book.Copies.Count(c => c.Status == CopyStatuses.Available),
            book.Copies.Select(c => new BookCopyDto(c.Id, c.BookId, c.CopyCode, c.ShelfLocation, c.Condition, c.Status)).ToList(),
            waitingRes + readyRes, waitingRes, readyRes, book.ReplacementPrice));
    }

    private static string? Validate(BookCreateDto d)
    {
        if (!d.PublicationYear.HasValue || d.PublicationYear < 1900 || d.PublicationYear > 2100)
            return "Năm xuất bản phải từ 1900 đến 2100.";
        if (string.IsNullOrWhiteSpace(d.Title) || d.Title.Length > 300) return "Tiêu đề không hợp lệ.";
        return null;
    }

    [Authorize(Roles = "Librarian,Admin")]
    [HttpPost]
    public async Task<IActionResult> Create(BookCreateDto d)
    {
        if (Validate(d) is string error) return Err(this, "VALIDATION_ERROR", error);
        if (await db.Categories.FindAsync(d.CategoryId) == null) return Err(this, "VALIDATION_ERROR", "Danh mục không tồn tại.");
        if (await db.Books.AnyAsync(b => b.Isbn == d.Isbn)) return Err(this, "DUPLICATE_ISBN", "ISBN đã tồn tại.");

        var book = new Book
        {
            Title = d.Title,
            Author = d.Author,
            Isbn = d.Isbn,
            CategoryId = d.CategoryId,
            Publisher = d.Publisher,
            PublicationYear = d.PublicationYear,
            Language = d.Language ?? "Tiếng Việt",
            PageCount = d.PageCount,
            Description = d.Description,
            CoverColor = d.CoverColor,
            ShelfLocation = d.ShelfLocation,
            ReplacementPrice = d.ReplacementPrice,
            IsActive = true,
        };
        db.Books.Add(book);
        await db.SaveChangesAsync();
        return StatusCode(201, ToListDto(book, null));
    }

    [Authorize(Roles = "Librarian,Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, BookUpdateDto d)
    {
        var book = await FilingBook(id);
        if (book == null) return Err(this, "NOT_FOUND", "Không tìm thấy đầu sách.", 404);
        if (!d.PublicationYear.HasValue || d.PublicationYear < 1900 || d.PublicationYear > 2100)
            return Err(this, "VALIDATION_ERROR", "Năm xuất bản phải từ 1900 đến 2100.");
        if (await db.Books.AnyAsync(x => x.Isbn == d.Isbn && x.Id != id)) return Err(this, "DUPLICATE_ISBN", "ISBN đã tồn tại.");

        book.Title = d.Title;
        book.Author = d.Author;
        book.Isbn = d.Isbn;
        book.CategoryId = d.CategoryId;
        book.Publisher = d.Publisher;
        book.PublicationYear = d.PublicationYear;
        book.Language = d.Language ?? book.Language;
        book.PageCount = d.PageCount;
        book.Description = d.Description;
        book.CoverColor = d.CoverColor;
        book.ShelfLocation = d.ShelfLocation;
        book.ReplacementPrice = d.ReplacementPrice ?? book.ReplacementPrice;
        book.IsActive = d.IsActive;
        book.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(new { message = "Đã cập nhật đầu sách." });
    }

    private async Task<Book?> FilingBook(int id)
        => await db.Books.FirstOrDefaultAsync(b => b.Id == id && b.IsActive);

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var book = await db.Books.FindAsync(id);
        if (book == null) return Err(this, "NOT_FOUND", "Không tìm thấy đầu sách.", 404);

        bool hasHistory = await db.Loans.AnyAsync(l => l.BookId == id
            || (l.BookCopyId != null && db.BookCopies.Any(c => c.BookId == id && c.Id == l.BookCopyId)));
        if (hasHistory)
        {
            book.IsActive = false;
            book.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            var copies = await db.BookCopies.Where(c => c.BookId == id).ToListAsync();
            db.BookCopies.RemoveRange(copies);
            db.Books.Remove(book);
        }
        await db.SaveChangesAsync();
        return Ok(new { message = hasHistory ? "Đã ngừng hiển thị đầu sách (soft-delete)." : "Đã xóa đầu sách." });
    }

    [Authorize(Roles = "Librarian,Admin")]
    [HttpPost("{id:int}/copies")]
    public async Task<IActionResult> AddCopy(int id, CopyCreateDto d)
    {
        if (await db.Books.FindAsync(id) == null) return Err(this, "NOT_FOUND", "Không tìm thấy đầu sách.", 404);
        if (await db.BookCopies.AnyAsync(c => c.CopyCode == d.CopyCode)) return Err(this, "DUPLICATE_COPY_CODE", "Mã bản sao đã tồn tại.");
        var status = d.Status ?? CopyStatuses.Available;
        if (!ValidCopyStatuses.Contains(status)) return Err(this, "VALIDATION_ERROR", "Trạng thái bản sao không hợp lệ.");

        var copy = new BookCopy
        {
            BookId = id,
            CopyCode = d.CopyCode,
            ShelfLocation = d.ShelfLocation,
            Condition = d.Condition ?? "Tốt",
            Status = status,
        };
        db.BookCopies.Add(copy);
        await db.SaveChangesAsync();
        return StatusCode(201, new BookCopyDto(copy.Id, copy.BookId, copy.CopyCode, copy.ShelfLocation, copy.Condition, copy.Status));
    }
}

public static class ValidCopyStatuses
{
    public static readonly string[] Statuses =
    {
        CopyStatuses.Available, CopyStatuses.Borrowed, CopyStatuses.Reserved,
        CopyStatuses.Repair, CopyStatuses.Lost, CopyStatuses.Damaged, CopyStatuses.Withdrawn,
    };

    public static bool Contains(string s) => Statuses.Contains(s);
}

[ApiController]
[Route("api/book-copies")]
[Authorize(Roles = "Librarian,Admin")]
public class BookCopiesController(AppDbContext db) : ControllerBase
{
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, CopyUpdateDto d)
    {
        var copy = await db.BookCopies.FindAsync(id);
        if (copy == null) return StatusCode(404, new ErrorResponse("NOT_FOUND", "Không tìm thấy bản sao."));
        if (d.Status != null && !ValidCopyStatuses.Contains(d.Status))
            return StatusCode(400, new ErrorResponse("VALIDATION_ERROR", "Trạng thái không hợp lệ."));
        copy.ShelfLocation = d.ShelfLocation ?? copy.ShelfLocation;
        copy.Condition = d.Condition ?? copy.Condition;
        copy.Status = d.Status ?? copy.Status;
        await db.SaveChangesAsync();
        return Ok(new BookCopyDto(copy.Id, copy.BookId, copy.CopyCode, copy.ShelfLocation, copy.Condition, copy.Status));
    }

    // P4: sách mất/hư tìm thấy lại -> về kệ (Available) + ghi audit; KHÔNG xóa lịch sử bồi thường đã tạo.
    [HttpPost("{id:int}/found")]
    public async Task<IActionResult> Found(int id, FoundCopyRequest req, CancellationToken ct)
    {
        var copy = await db.BookCopies.FindAsync(new object[] { id }, ct);
        if (copy == null) return StatusCode(404, new ErrorResponse("NOT_FOUND", "Không tìm thấy bản sao."));
        if (copy.Status != CopyStatuses.Lost && copy.Status != CopyStatuses.Damaged)
            return StatusCode(400, new ErrorResponse("INVALID_STATE", "Chỉ đánh dấu tìm thấy cho bản sao đang ở trạng thái Mất (Lost) hoặc Hư hỏng (Damaged)."));
        var actor = int.Parse(User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier)!);
        copy.Status = CopyStatuses.Available;
        if (!string.IsNullOrWhiteSpace(req.Note)) copy.Condition = req.Note.Trim();
        Services.LoanService.AddAudit(db, actor, "CopyFound", "BookCopy", copy.Id, $"Bản sao {copy.CopyCode} được đánh dấu tìm thấy và đưa về kệ.{(string.IsNullOrWhiteSpace(req.Note) ? "" : " Ghi chú: " + req.Note.Trim())} Tiền bồi thường đã ghi trước đó không bị xóa (chỉ Admin mới miễn được).");
        await db.SaveChangesAsync(ct);
        return Ok(new BookCopyDto(copy.Id, copy.BookId, copy.CopyCode, copy.ShelfLocation, copy.Condition, copy.Status));
    }
}

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = "Librarian,Admin")]
public class DashboardController(AppDbContext db, Services.LoanService loans) : ControllerBase
{
    [HttpGet("loan-rule")]
    public async Task<IActionResult> LoanRule(CancellationToken ct)
    {
        var r = await loans.GetRuleAsync(ct);
        return Ok(new LoanRuleDto(r.MaxBooks, r.LoanDays, r.RenewalDays, r.MaxRenewals, r.PickupWindowHours, r.DailyFine, r.BlockOnOverdue, r.BlockOnUnpaidFine));
    }

    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        await loans.ExpireOverduePickupsAsync(ct);
        var todayVn = Services.LoanService.VnToday();
        var borrowed = await db.Loans
            .Where(l => l.Status == LoanStatuses.Borrowed || l.Status == LoanStatuses.Overdue).ToListAsync(ct);
        int overdue = borrowed.Count(l => Services.LoanService.IsOverdueLoan(l, todayVn));
        var unpaid = await db.Fines.Where(f => f.Status == FineStatuses.Unpaid).ToListAsync(ct);
        // Returns today tính theo ngày VN: ReturnDate (UTC) trong ngày hôm nay VN.
        var startUtc = todayVn.ToDateTime(TimeOnly.MinValue).AddHours(-7);
        int returnsToday = await db.Loans.CountAsync(l => l.Status == LoanStatuses.Returned
            && l.ReturnDate != null && l.ReturnDate >= startUtc && l.ReturnDate < startUtc.AddDays(1), ct);

        return Ok(new DashboardDto(
            await db.Books.CountAsync(b => b.IsActive, ct),
            await db.BookCopies.CountAsync(ct),
            await db.BookCopies.CountAsync(c => c.Status == CopyStatuses.Available, ct),
            borrowed.Count,
            await db.Loans.CountAsync(l => l.Status == LoanStatuses.PendingApproval, ct),
            await db.Loans.CountAsync(l => l.Status == LoanStatuses.ApprovedWaitingPickup, ct),
            overdue,
            unpaid.Count,
            unpaid.Sum(f => f.Amount),
            returnsToday,
            await db.Users.CountAsync(u => u.IsActive, ct),
            await db.Categories.CountAsync(c => c.IsActive, ct),
            await db.Reservations.CountAsync(r => r.Status == ReservationStatuses.Waiting, ct),
            await db.Reservations.CountAsync(r => r.Status == ReservationStatuses.ReadyForPickup, ct),
            await db.Books.CountAsync(ct),
            await db.Users.CountAsync(u => u.IsActive && u.Role == Roles.Student, ct),
            await db.Users.CountAsync(u => !u.IsActive, ct),
            await db.Users.CountAsync(ct)));
    }
}
