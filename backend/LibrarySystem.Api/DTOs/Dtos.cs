using System.ComponentModel.DataAnnotations;

namespace LibrarySystem.Api.DTOs;

// ---------- Auth ----------
public record LoginRequest([Required] string Username, [Required] string Password);
public record ChangePasswordRequest([Required] string CurrentPassword, [Required] string NewPassword);

public record UserDto(
    int Id, string Username, string FullName, string Email, string Role,
    string? ClassCode, string? Faculty, string? Phone,
    DateTime? CardIssuedAt, DateTime? CardExpiresAt, bool IsActive,
    int ActiveLoanCount, int UnpaidFineCount, decimal UnpaidFineTotal,
    string? LockReason = null);

public record LoginResponse(string Token, DateTime ExpiresAt, UserDto User);

// ---------- Catalog ----------
public record CategoryDto(
    int Id, string Name, string Slug, string? Description, int DisplayOrder, int BookCount, int CopyCount);

public record BookListDto(
    int Id, string Title, string Author, string Isbn, int CategoryId,
    string? CategoryName, string? Publisher, int? PublicationYear, string Language,
    int? PageCount, string? CoverColor, string? ShelfLocation,
    int TotalCopies, int AvailableCopies, bool IsAvailable,
    int ReservationCount = 0, int WaitingReservations = 0, int ReadyReservations = 0,
    decimal? ReplacementPrice = null);

public record BookCopyDto(
    int Id, int BookId, string CopyCode, string? ShelfLocation, string Condition, string Status);

public record BookDetailDto(
    int Id, string Title, string Author, string Isbn, int CategoryId,
    string? CategoryName, string? Publisher, int? PublicationYear, string Language,
    int? PageCount, string? Description, string? CoverColor, string? ShelfLocation,
    int TotalCopies, int AvailableCopies, List<BookCopyDto> Copies,
    int ReservationCount = 0, int WaitingReservations = 0, int ReadyReservations = 0,
    decimal? ReplacementPrice = null);

public record BookCreateDto(
    [Required] string Title, [Required] string Author, [Required] string Isbn,
    [Required] int CategoryId, string? Publisher, int? PublicationYear, string? Language,
    int? PageCount, string? Description, string? CoverColor, string? ShelfLocation, decimal? ReplacementPrice = null);

public record BookUpdateDto(
    [Required] string Title, [Required] string Author, [Required] string Isbn,
    [Required] int CategoryId, string? Publisher, int? PublicationYear, string? Language,
    int? PageCount, string? Description, string? CoverColor, string? ShelfLocation,
    bool IsActive = true, decimal? ReplacementPrice = null);

public record CopyCreateDto([Required] string CopyCode, string? ShelfLocation, string? Condition, string? Status);
public record CopyUpdateDto(string? ShelfLocation, string? Condition, string? Status);

// ---------- P2: Loans ----------
public record RegisterLoanRequest([Required] int BookId, string? Note);
public record RejectLoanRequest([Required] string Reason);
public record ReturnLoanRequest(string? LoanCode, string? CopyCode, string? Condition, string? Note,
    // P4: Normal | Damaged | Lost. CompensationAmount: số tiền bồi thường thủ thư nhập (VNĐ); nếu null khi Lost/Damaged sẽ dùng Book.ReplacementPrice (nếu có).
    string? Outcome, decimal? CompensationAmount);
public record FinePayRequest(string? PaymentMethod, string? Note);
public record FineWaiveRequest([Required] string Reason);

// Trạng thái suy diễn cho hiển thị: thêm "Overdue" khi Borrowed + DueDate < hôm nay (giờ VN).
public record LoanDto(
    int Id, string LoanCode, string Status, string DisplayStatus,
    int StudentId, string StudentName, string StudentCode, string? ClassCode,
    int? BookId, string BookTitle, string Author, string? CoverColor,
    string? CopyCode, string? ShelfLocation,
    DateTime RegistrationDate, DateTime? ApprovedDate, int? ApprovedById,
    DateTime? PickupDeadline, DateTime? BorrowDate, DateTime? DueDate, DateTime? ReturnDate,
    int RenewalCount, string? Note, string? Reason,
    int DaysRemaining, bool IsOverdue, int OverdueDays,
    decimal? FineAmount, string? FineStatus, int? FineId);

/// <summary>Kết quả xử lý trả sách: tóm tắt để thủ thư xác nhận, có breakdown phạt.</summary>
public record ReturnResultDto(
    LoanDto Loan, int OverdueDays, decimal DailyRate, decimal FineAmount,
    int? FineId, string Message);

/// <summary>Danh sách kiểm tra đủ điều kiện mượn — hiển thị lý do chặn trước khi sinh viên bấm đăng ký.</summary>
public record EligibilityDto(
    bool Eligible, List<EligibilityCheckDto> Checks,
    int ActiveCount, int MaxBooks, bool HasOverdue, bool HasUnpaidFine,
    decimal UnpaidFineTotal, DateTime? CardExpiresAt);

public record EligibilityCheckDto(string Code, string Label, bool Passed, string? Detail);

// ---------- P2: Fines ----------
public record FineDto(
    int Id, int LoanId, string LoanCode, int StudentId,
    string StudentName, string StudentCode, string BookTitle, string? CopyCode,
    int OverdueDays, decimal DailyRate, decimal Amount,
    string? Reason, string Status, DateTime CreatedAt,
    DateTime? DueDate, DateTime? ReturnDate,
    DateTime? PaidDate, string? PaymentMethod, int? CollectedById, int? WaivedById, string? Note,
    string ChargeType = "Overdue");

// ---------- P2: Notifications ----------
public record NotificationDto(
    int Id, string Type, string Title, string Message,
    string? RelatedEntity, int? RelatedId, bool IsRead, DateTime CreatedAt);

// ---------- Common ----------
public record PagedResult<T>(List<T> Items, int TotalCount, int Page, int PageSize, int TotalPages);

public record DashboardDto(
    int TotalTitles, int TotalCopies, int AvailableCopies,
    int ActiveLoans, int PendingApprovals, int ApprovedWaitingPickup, int OverdueLoans,
    int UnpaidFines, decimal UnpaidFineAmount, int ReturnsToday,
    int TotalUsers, int TotalCategories,
    int WaitingReservations = 0, int ReadyReservations = 0,
    // P4: định nghĩa đếm thống nhất (khớp demo-reset snapshot & docs/api.md).
    int TotalTitlesAll = 0, int ActiveReaders = 0, int LockedAccounts = 0, int TotalAccounts = 0);

// ---------- P3: LoanRule (đọc từ API cho preview trả sách) ----------
public record LoanRuleDto(
    int MaxBooks, int LoanDays, int RenewalDays, int MaxRenewals,
    int PickupWindowHours, decimal DailyFine, bool BlockOnOverdue, bool BlockOnUnpaidFine);

// ---------- P3: Reservations ----------
public record ReservationCreateRequest([Required] int BookId);
public record ReservationCancelRequest(string? Reason);

public record ReservationDto(
    int Id, int StudentId, string StudentName, string StudentCode, string? ClassCode,
    int? BookId, string BookTitle, string Author, string? CoverColor,
    string? CopyCode, string Status, string DisplayStatus,
    DateTime CreatedAt, DateTime? PickupDeadline, DateTime? ExpiryDate,
    int QueuePosition, int QueueLength, string? Reason, int? LoanId);

public record ReservationEligibilityDto(
    bool CanReserve, bool IsOutOfStock, bool AlreadyReserved, bool HasActiveLoanOfTitle,
    int QueueLength, int WaitingCount, int ReadyCount, int? MyQueuePosition,
    string? MyReservationStatus, List<EligibilityCheckDto> Checks);

public record MyReservationSummaryDto(
    int WaitingCount, int ReadyCount);

// ---------- P3: Users / readers ----------
public record UserCreateRequest(
    [Required] string Username, [Required] string FullName, [Required] string Email,
    [Required] string Password, string? Role, string? ClassCode, string? Faculty, string? Phone,
    DateTime? CardIssuedAt, DateTime? CardExpiresAt);

public record UserUpdateRequest(
    [Required] string FullName, [Required] string Email,
    string? ClassCode, string? Faculty, string? Phone,
    DateTime? CardIssuedAt, DateTime? CardExpiresAt,
    string? Role, bool? IsActive);

public record UserLockRequest([Required] string Reason);
public record UserResetPasswordRequest([Required] string TemporaryPassword);

public record UserCreatedResponse(UserDto User, string TemporaryPassword);

public record ReaderDetailDto(
    UserDto User,
    List<LoanDto> ActiveLoans, List<LoanDto> PendingLoans,
    List<ReservationDto> ActiveReservations,
    List<FineDto> UnpaidFines, List<FineDto> RecentFines,
    int OverdueCount, int TotalLoans);

public record ErrorResponse(string Code, string Message, object? Details = null);
