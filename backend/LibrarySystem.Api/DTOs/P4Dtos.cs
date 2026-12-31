namespace LibrarySystem.Api.DTOs;

// ---------- P4: Import ----------
public record ImportFieldErrorDto(string Field, string Message);
public record ImportRowDto(
    int RowNumber, string? Title, string? Author, string? Isbn, string? Category,
    string? Publisher, int? PublicationYear, string? Language, int? PageCount,
    string? Description, string? ShelfLocation, string? CopyCodes, int? CopyQuantity,
    string? CopyCondition, decimal? ReplacementPrice,
    string Status, string Action, List<ImportFieldErrorDto> Errors, List<string> Warnings);
public record ImportPreviewDto(
    string Mode, string FileName, int TotalRows, int ValidRows, int InvalidRows,
    int CreateTitles, int UpdateTitles, int AddCopiesTitles, int CreateCategories,
    List<ImportRowDto> Rows);
public record ImportResultDto(
    string Mode, string FileName, int TotalRows, int CreatedTitles, int UpdatedTitles,
    int CreatedCopies, int CreatedCategories, int SkippedRows, List<ImportRowDto> Errors);

// ---------- P4: Reports ----------
public record LoansByMonthDto(string Month, int Registrations, int Approvals, int Pickups, int Returns, int OverdueReturns);
public record OverdueReportRowDto(int LoanId, string LoanCode, int StudentId, string StudentName, string StudentCode, string BookTitle, string? CopyCode, DateTime? DueDate, int OverdueDays, decimal EstimatedFine);
public record FineMonthRowDto(string Month, string Status, string ChargeType, int Count, decimal Amount);
public record FineSummaryDto(List<FineMonthRowDto> ByMonth, int UnpaidCount, decimal UnpaidAmount, int PaidCount, decimal PaidAmount, int WaivedCount, decimal WaivedAmount, int LostCount, decimal LostAmount, int DamagedCount, decimal DamagedAmount);
public record InventoryCategoryRowDto(int CategoryId, string CategoryName, int Titles, int TotalCopies, int Available, int Borrowed, int Reserved, int Repair, int Lost, int Damaged, int Withdrawn);
public record InventorySummaryDto(List<InventoryCategoryRowDto> ByCategory, int TotalTitles, int TotalCopies, int Available, int Borrowed, int Reserved, int Repair, int Lost, int Damaged, int Withdrawn);
public record TopBookRowDto(int BookId, string Title, string Author, string? CategoryName, int BorrowCount);
public record TopReaderRowDto(int UserId, string FullName, string Username, string? ClassCode, int LoanCount, int OverdueCount, decimal UnpaidFineAmount);
public record ReservationReportDto(int Waiting, int ReadyForPickup, int Fulfilled, int Cancelled, int Expired, double AvgWaitHours, int FulfilledInPeriod);

// ---------- P4: Loan rule settings ----------
public record LoanRuleUpdateRequest(int MaxBooks, int LoanDays, int RenewalDays, int MaxRenewals, int PickupWindowHours, decimal DailyFine, bool BlockOnOverdue, bool BlockOnUnpaidFine);

// ---------- P4: Audit ----------
public record AuditLogDto(int Id, int ActorUserId, string ActorName, string Action, string EntityType, int? EntityId, string? Summary, DateTime CreatedAt);

// ---------- P4: Lost/damaged + found ----------
public record MarkLostRequest(decimal? CompensationAmount, string? Reason);
public record MarkDamagedRequest(decimal? CompensationAmount, string? Reason, string? Condition);
public record FoundCopyRequest(string? Note);

// ---------- P4: Demo cleanup/reset ----------
public record DemoCleanupRequest([System.ComponentModel.DataAnnotations.Required] string Confirmation);
public record DemoResetRequest([System.ComponentModel.DataAnnotations.Required] string Confirmation);
public record CountSnapshotDto(int TotalTitles, int ActiveTitles, int TotalCopies, int AvailableCopies, int TotalAccounts, int ActiveReaders, int LockedAccounts, int ActiveLoans, int PendingApprovals, int WaitingPickup, int OverdueLoans, int WaitingReservations, int ReadyReservations);
public record DemoCleanupResultDto(CountSnapshotDto Before, CountSnapshotDto After, int RemovedBooks, int RemovedUsers, int RemovedCopies, int RemovedLoans, int RemovedReservations, int RemovedFines, List<string> RemovedBookTitles, List<string> RemovedUsernames);
public record DemoResetResultDto(CountSnapshotDto After);
