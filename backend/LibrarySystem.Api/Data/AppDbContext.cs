using LibrarySystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<BookCopy> BookCopies => Set<BookCopy>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<Fine> Fines => Set<Fine>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<LoanRule> LoanRules => Set<LoanRule>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.Email);
            e.Property(x => x.Role).HasMaxLength(30);
        });

        b.Entity<Category>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Name).HasMaxLength(150);
        });

        b.Entity<Book>(e =>
        {
            e.HasIndex(x => x.Isbn).IsUnique();
            e.HasIndex(x => x.Title);
            e.HasOne(x => x.Category).WithMany(c => c.Books)
                .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.ReplacementPrice).HasPrecision(18, 0);
        });

        b.Entity<BookCopy>(e =>
        {
            e.HasIndex(x => x.CopyCode).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasOne(x => x.Book).WithMany(x => x.Copies)
                .HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Loan>(e =>
        {
            e.HasIndex(x => x.LoanCode).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasOne(x => x.Student).WithMany(u => u.Loans)
                .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            // Bản sao cụ thể (nullable): null khi PendingApproval, gán khi duyệt. Restrict để giữ lịch sử.
            e.HasOne(x => x.BookCopy).WithMany()
                .HasForeignKey(x => x.BookCopyId).OnDelete(DeleteBehavior.Restrict);
            // Đầu sách (nullable): redundancy để tìm theo đầu sách kể cả khi chưa gán bản sao.
            // DeleteBehavior.Restrict: không xóa đầu sách có lịch sử mượn.
            e.HasOne(x => x.Book).WithMany()
                .HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Fine>(e =>
        {
            e.HasOne(x => x.Student).WithMany(u => u.Fines)
                .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Loan).WithMany(l => l.Fines)
                .HasForeignKey(x => x.LoanId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Amount).HasPrecision(18, 0);
            e.Property(x => x.DailyRate).HasPrecision(18, 0);
        });

        b.Entity<Reservation>(e =>
        {
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.BookId);
            e.HasOne(x => x.Student).WithMany(u => u.Reservations)
                .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Book).WithMany()
                .HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.BookCopy).WithMany()
                .HasForeignKey(x => x.BookCopyId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<LoanRule>(e => e.Property(x => x.DailyFine).HasPrecision(18, 0));
    }
}
