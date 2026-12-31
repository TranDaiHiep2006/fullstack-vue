namespace LibrarySystem.Api.Models;

public static class Roles
{
    public const string Student = "Student";
    public const string Librarian = "Librarian";
    public const string Admin = "Admin";
}

public static class CopyStatuses
{
    public const string Available = "Available";
    public const string Borrowed = "Borrowed";
    public const string Reserved = "Reserved";
    public const string Repair = "Repair";
    public const string Lost = "Lost";
    public const string Damaged = "Damaged";
    public const string Withdrawn = "Withdrawn";
}

public static class LoanStatuses
{
    public const string PendingApproval = "PendingApproval";
    public const string ApprovedWaitingPickup = "ApprovedWaitingPickup";
    public const string Borrowed = "Borrowed";
    public const string Returned = "Returned";
    public const string Overdue = "Overdue";
    public const string Cancelled = "Cancelled";
    public const string Rejected = "Rejected";
    public const string Lost = "Lost";
}

public static class FineStatuses
{
    public const string Unpaid = "Unpaid";
    public const string Paid = "Paid";
    public const string Waived = "Waived";
}

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Student;
    public string? ClassCode { get; set; }
    public string? Faculty { get; set; }
    public string? Phone { get; set; }
    public DateTime? CardIssuedAt { get; set; }
    public DateTime? CardExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;
    public string? LockReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Loan> Loans { get; set; } = new List<Loan>();
    public ICollection<Fine> Fines { get; set; } = new List<Fine>();
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? Description { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Book> Books { get; set; } = new List<Book>();
}

public class Book
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Author { get; set; } = "";
    public string Isbn { get; set; } = "";
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
    public string? Publisher { get; set; }
    public int? PublicationYear { get; set; }
    public string Language { get; set; } = "Tiếng Việt";
    public int? PageCount { get; set; }
    public string? Description { get; set; }
    public string? CoverColor { get; set; }
    public string? ShelfLocation { get; set; }
    // P4: giá thay thế khi mất sách (VNĐ). Nullable — khi nhập/xử lý mất sách, thủ thư có thể nhập số tiền bồi thường trực tiếp nếu chưa có giá này.
    public decimal? ReplacementPrice { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<BookCopy> Copies { get; set; } = new List<BookCopy>();
}

public class BookCopy
{
    public int Id { get; set; }
    public int BookId { get; set; }
    public Book? Book { get; set; }
    public string CopyCode { get; set; } = "";
    public string? ShelfLocation { get; set; }
    public string Condition { get; set; } = "Tốt";
    public string Status { get; set; } = CopyStatuses.Available;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Loan
{
    public int Id { get; set; }
    public string LoanCode { get; set; } = "";
    public int StudentId { get; set; }
    public User? Student { get; set; }

    // Đầu sách đăng ký mượn. Cần thiết cả khi chưa được duyệt (chưa gán bản sao cụ thể).
    public int? BookId { get; set; }
    public Book? Book { get; set; }

    // Bản sao cụ thể — chỉ được gán khi thủ thư duyệt (AllocatedCopy). Null ở trạng thái PendingApproval.
    public int? BookCopyId { get; set; }
    public BookCopy? BookCopy { get; set; }

    public DateTime RegistrationDate { get; set; } = DateTime.UtcNow;
    public DateTime? ApprovedDate { get; set; }
    public int? ApprovedById { get; set; }
    public DateTime? PickupDeadline { get; set; }
    public DateTime? BorrowDate { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? ReturnDate { get; set; }
    public int RenewalCount { get; set; }
    public string Status { get; set; } = LoanStatuses.PendingApproval;

    // Ghi chú khi đăng ký mượn (tùy chọn từ sinh viên).
    public string? Note { get; set; }

    // Lý do từ chối (Rejected) hoặc lý do hủy (Cancelled) — bắt buộc khi từ chối.
    public string? Reason { get; set; }

    public ICollection<Fine> Fines { get; set; } = new List<Fine>();
}

public static class FineChargeTypes
{
    public const string Overdue = "Overdue";
    public const string LostBook = "LostBook";
    public const string DamagedBook = "DamagedBook";
}

public class Fine
{
    public int Id { get; set; }
    // P4: Overdue | LostBook | DamagedBook — tách bạch phạt quá hạn khỏi tiền bồi thường mất/hư sách trong danh sách & báo cáo.
    public string ChargeType { get; set; } = FineChargeTypes.Overdue;
    public int LoanId { get; set; }
    public Loan? Loan { get; set; }
    public int StudentId { get; set; }
    public User? Student { get; set; }
    public int OverdueDays { get; set; }
    public decimal DailyRate { get; set; } = 5000;
    public decimal Amount { get; set; }
    public string? Reason { get; set; }
    public string Status { get; set; } = FineStatuses.Unpaid;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidDate { get; set; }
    public string? PaymentMethod { get; set; }
    public int? CollectedById { get; set; }
    public int? WaivedById { get; set; }
    public string? Note { get; set; }
}

public static class ReservationStatuses
{
    public const string Waiting = "Waiting";
    public const string ReadyForPickup = "ReadyForPickup";
    public const string Fulfilled = "Fulfilled";
    public const string Cancelled = "Cancelled";
    public const string Expired = "Expired";
    public static readonly string[] Active = { Waiting, ReadyForPickup };
}

public class Reservation
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public User? Student { get; set; }
    public int BookId { get; set; }
    public Book? Book { get; set; }
    // Bản sao được giữ cho lượt đặt trước khi sách về (ReadyForPickup); null khi đang Waiting.
    public int? BookCopyId { get; set; }
    public BookCopy? BookCopy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    // Hạn lấy sách khi ReadyForPickup (= PickupDeadline); giữ tên cũ ExpiryDate để tương thích seed P1.
    public DateTime? ExpiryDate { get; set; }
    public DateTime? PickupDeadline { get; set; }
    public DateTime? FulfilledAt { get; set; }
    public int? LoanId { get; set; }
    public string? Reason { get; set; }
    public int QueuePosition { get; set; } = 1;
    public string Status { get; set; } = ReservationStatuses.Waiting;
}

public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? RelatedEntity { get; set; }
    public int? RelatedId { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class LoanRule
{
    public int Id { get; set; }
    public int MaxBooks { get; set; } = 5;
    public int LoanDays { get; set; } = 14;
    public int RenewalDays { get; set; } = 7;
    public int MaxRenewals { get; set; } = 1;
    public int PickupWindowHours { get; set; } = 48;
    public decimal DailyFine { get; set; } = 5000;
    public bool BlockOnOverdue { get; set; } = true;
    public bool BlockOnUnpaidFine { get; set; } = true;
}

public class AuditLog
{
    public int Id { get; set; }
    public int ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public int? EntityId { get; set; }
    public string? Summary { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
