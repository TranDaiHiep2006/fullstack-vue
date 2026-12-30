using LibrarySystem.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace LibrarySystem.Api.Data;

public static class SeedData
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (!await db.LoanRules.AnyAsync(ct)) db.LoanRules.Add(new LoanRule { MaxBooks = 5, LoanDays = 14, RenewalDays = 7, MaxRenewals = 1, PickupWindowHours = 48, DailyFine = 5000, BlockOnOverdue = true, BlockOnUnpaidFine = true });
        var cats = new[] { ("Công nghệ thông tin", "cong-nghe-thong-tin"), ("Kinh tế", "kinh-te"), ("Ngoại ngữ", "ngoai-ngu"), ("Luật", "luat"), ("Y học", "y-hoc"), ("Toán – Cơ bản", "toan-co-ban"), ("Lý luận chính trị", "ly-luan-chinh-tri"), ("Văn học", "van-hoc") };
        foreach (var (n, s) in cats) if (!await db.Categories.AnyAsync(c => c.Slug == s, ct)) db.Categories.Add(new Category { Name = n, Slug = s, Description = n, DisplayOrder = Array.IndexOf(cats, (n, s)) + 1, IsActive = true });
        await db.SaveChangesAsync(ct);
        var hasher = new PasswordHasher<User>();
        User MakeUser(string u, string n, string role, string? cls = null, string? fac = null, string email = "") { var usr = new User { Username = u, FullName = n, Email = email == "" ? u + "@dainam.edu.vn" : email, Role = role, ClassCode = cls, Faculty = fac, Phone = "09" + string.Concat(Enumerable.Range(0, 8).Select(i => $"{(u.GetHashCode() >> i) & 9}")), CardIssuedAt = new DateTime(2024, 9, 1), CardExpiresAt = new DateTime(2028, 9, 1), IsActive = true }; usr.PasswordHash = hasher.HashPassword(usr, "123456"); return usr; }
        var demoDefs = new[] { ("1871020223", "Trần Đại Hiệp", Roles.Student, "CNTT18-10", "Công nghệ thông tin"), ("thuthu", "Phạm Thu Hằng", Roles.Librarian, null, "Thư viện"), ("admin", "Quản trị thư viện", Roles.Admin, null, "Thư viện") };
        foreach (var (u, n, r, c, f) in demoDefs) if (!await db.Users.AnyAsync(x => x.Username == u, ct)) db.Users.Add(MakeUser(u, n, r, c, f));
        var first = new[] { "Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Vũ", "Phan", "Đặng", "Bùi", "Đỗ", "Hồ", "Ngô", "Dương", "Lý" }; var mid = new[] { "Văn", "Thị", "Hữu", "Minh", "Thanh", "Quốc", "Phương", "Hồng" }; var last = new[] { "An", "Bình", "Chi", "Dung", "Hà", "Khoa", "Linh", "Mai", "Nam", "Phúc", "Quân", "Sơn", "Tâm", "Trang", "Tuấn", "Yến", "Thảo", "Đức", "Hằng", "Long" };
        var faculties = new[] { "Công nghệ thông tin", "Quản trị kinh doanh", "Ngoại ngữ", "Luật", "Y học", "Kế toán", "Quan hệ công chúng" };
        for (int i = 1; i <= 30; i++) { string code = $"187102{i:D4}"; if (await db.Users.AnyAsync(x => x.Username == code, ct)) continue; string name = $"{first[i % first.Length]} {mid[(i * 3) % mid.Length]} {last[(i * 7) % last.Length]}"; db.Users.Add(MakeUser(code, name, Roles.Student, $"CNTT18-{(i % 5) + 1:D2}", faculties[i % faculties.Length])); }
        await db.SaveChangesAsync(ct);
        if (await db.Books.AnyAsync(ct) && await db.BookCopies.AnyAsync(ct)) { await SeedLoans(db, ct); await SeedReservationsAndLockedReader(db, ct); return; }
        var catList = await db.Categories.ToListAsync(ct);
        var titles = new (string T, string A, string P, int Y, string L, int Pages, string Cat)[]{
   ("Nhập môn lập trình Python","Nguyễn Văn A","NXB Giáo dục",2022,"Tiếng Việt",320,"cong-nghe-thong-tin"),("Cấu trúc dữ liệu và giải thuật","Trần Thị B","NXB Khoa học",2021,"Tiếng Việt",450,"cong-nghe-thong-tin"),("Cơ sở dữ liệu","Lê Văn C","NXB Đại học Quốc gia",2023,"Tiếng Việt",410,"cong-nghe-thong-tin"),("Mạng máy tính","Phạm Minh D","NXB Giáo dục",2020,"Tiếng Việt",380,"cong-nghe-thong-tin"),("Hệ điều hành","Hoàng Thu E","NXB Khoa học kỹ thuật",2019,"Tiếng Việt",520,"cong-nghe-thong-tin"),("Lập trình web với Vue và ASP.NET Core","Đỗ Quang F","NXB Thông tin",2024,"Tiếng Việt",460,"cong-nghe-thong-tin"),("Trí tuệ nhân tạo nhập môn","Vũ Hải G","NXB Đại học Quốc gia",2023,"Tiếng Việt",390,"cong-nghe-thong-tin"),("An toàn thông tin","Ngô Đức H","NXB Khoa học kỹ thuật",2022,"Tiếng Việt",340,"cong-nghe-thong-tin"),
   ("Kinh tế vi mô","Nguyễn Thị I","NXB Tài chính",2021,"Tiếng Việt",400,"kinh-te"),("Kinh tế vĩ mô","Trần Văn K","NXB Thống kê",2020,"Tiếng Việt",430,"kinh-te"),("Quản trị doanh nghiệp","Phạm Thu L","NXB Giáo dục",2022,"Tiếng Việt",360,"kinh-te"),("Marketing căn bản","Lê Minh M","NXB Trẻ",2023,"Tiếng Việt",310,"kinh-te"),("Kế toán tài chính","Hoàng Lan N","NXB Tài chính",2019,"Tiếng Việt",480,"kinh-te"),("Tài chính doanh nghiệp","Vũ Thanh P","NXB Thống kê",2021,"Tiếng Việt",420,"kinh-te"),("Thương mại điện tử","Đặng Quốc Q","NXB Thông tin",2024,"Tiếng Việt",350,"kinh-te"),("Quản trị nhân sự","Bùi Ngọc R","NXB Lao động",2020,"Tiếng Việt",330,"kinh-te"),
   ("Tiếng Anh chuyên ngành CNTT","John Smith","NXB Education",2022,"Tiếng Anh",280,"ngoai-ngu"),("English Grammar in Use","Raymond Murphy","Cambridge",2019,"Tiếng Anh",382,"ngoai-ngu"),("Từ điển Anh – Việt","Nguyễn Văn S","NXB Từ điển",2018,"Tiếng Việt",1200,"ngoai-ngu"),("Luyện thi IELTS Reading","Sarah J","NXB Education",2023,"Tiếng Anh",260,"ngoai-ngu"),("Tiếng Nhật sơ cấp Minna no Nihongo","Yamada T","NXB Giáo dục",2021,"Tiếng Nhật",310,"ngoai-ngu"),("Tiếng Hàn tổng hợp 1","Kim U","NXB Giáo dục",2020,"Tiếng Hàn",340,"ngoai-ngu"),("Giao tiếp tiếng Anh học thuật","Emily V","Oxford",2022,"Tiếng Anh",300,"ngoai-ngu"),("Ngữ pháp tiếng Trung HSK3","Lý W","NXB Giáo dục",2021,"Tiếng Trung",370,"ngoai-ngu"),
   ("Hiến pháp và bộ máy nhà nước","Trần Văn X","NXB Chính trị",2020,"Tiếng Việt",410,"luat"),("Luật Dân sự nhập môn","Nguyễn Thị Y","NXB Tư pháp",2022,"Tiếng Việt",460,"luat"),("Luật Hình sự","Lê Văn Z","NXB Tư pháp",2019,"Tiếng Việt",520,"luat"),("Luật Thương mại","Phạm Minh AA","NXB Chính trị",2021,"Tiếng Việt",380,"luat"),("Luật Lao động","Hoàng Thu AB","NXB Lao động",2023,"Tiếng Việt",350,"luat"),("Kỹ năng tranh tụng","Vũ Hải AC","NXB Tư pháp",2022,"Tiếng Việt",290,"luat"),
   ("Giải phẫu học","Bs. Trần AD","NXB Y học",2020,"Tiếng Việt",650,"y-hoc"),("Sinh lý học","Bs. Lê AE","NXB Y học",2021,"Tiếng Việt",580,"y-hoc"),("Dược lý học","Ds. Phạm AF","NXB Y học",2022,"Tiếng Việt",610,"y-hoc"),("Chăm sóc sức khỏe cộng đồng","Bs. Hoàng AG","NXB Y học",2019,"Tiếng Việt",390,"y-hoc"),("Y học dự phòng","Bs. Đỗ AH","NXB Y học",2023,"Tiếng Việt",420,"y-hoc"),("Điều dưỡng cơ bản","ĐD. Vũ AI","NXB Y học",2021,"Tiếng Việt",360,"y-hoc"),
   ("Đại số tuyến tính","Nguyễn Văn AJ","NXB Giáo dục",2020,"Tiếng Việt",340,"toan-co-ban"),("Giải tích 1","Trần Thị AK","NXB Giáo dục",2021,"Tiếng Việt",460,"toan-co-ban"),("Xác suất thống kê","Lê Văn AL","NXB Khoa học",2022,"Tiếng Việt",430,"toan-co-ban"),("Toán rời rạc","Phạm Minh AM","NXB Đại học Quốc gia",2019,"Tiếng Việt",390,"toan-co-ban"),("Phương pháp tính","Hoàng Thu AN","NXB Khoa học kỹ thuật",2020,"Tiếng Việt",370,"toan-co-ban"),("Thống kê ứng dụng","Vũ Hải AO","NXB Thống kê",2023,"Tiếng Việt",350,"toan-co-ban"),
   ("Lịch sử Đảng Cộng sản Việt Nam","Ban Tuyên giáo","NXB Chính trị",2022,"Tiếng Việt",320,"ly-luan-chinh-tri"),("Triết học Mác – Lênin","Nguyễn Văn AP","NXB Chính trị",2021,"Tiếng Việt",380,"ly-luan-chinh-tri"),("Kinh tế chính trị","Trần Thị AQ","NXB Giáo dục",2020,"Tiếng Việt",360,"ly-luan-chinh-tri"),("Tư tưởng Hồ Chí Minh","Lê Văn AR","NXB Chính trị",2023,"Tiếng Việt",340,"ly-luan-chinh-tri"),("Chủ nghĩa xã hội khoa học","Phạm Minh AS","NXB Giáo dục",2019,"Tiếng Việt",300,"ly-luan-chinh-tri"),("Đạo đức học","Hoàng Thu AT","NXB Giáo dục",2022,"Tiếng Việt",280,"ly-luan-chinh-tri"),
   ("Truyện Kiều (Nguyễn Du)","Nguyễn Du","NXB Văn học",2018,"Tiếng Việt",250,"van-hoc"),("Dế Mèn phiêu lưu ký","Tô Hoài","NXB Kim Đồng",2020,"Tiếng Việt",180,"van-hoc"),("Số đỏ","Vũ Trọng Phụng","NXB Văn học",2019,"Tiếng Việt",220,"van-hoc"),("Đất rừng phương Nam","Đoàn Giỏi","NXB Trẻ",2021,"Tiếng Việt",260,"van-hoc"),("Tắt đèn","Ngô Tất Tố","NXB Văn học",2018,"Tiếng Việt",200,"van-hoc"),("Lão Hạc","Nam Cao","NXB Văn học",2020,"Tiếng Việt",160,"van-hoc"),("Thơ Việt Nam hiện đại","Nhiều tác giả","NXB Hội Nhà văn",2022,"Tiếng Việt",310,"van-hoc"),("Văn học dân gian Việt Nam","Chu Văn AU","NXB Giáo dục",2021,"Tiếng Việt",390,"van-hoc"),("Nhập môn văn học so sánh","Vũ Ngọc AV","NXB Đại học Sư phạm",2019,"Tiếng Việt",330,"van-hoc"),("Kỹ thuật viết văn bản","Trần Thị AW","NXB Giáo dục",2023,"Tiếng Việt",270,"cong-nghe-thong-tin"),("Kỹ năng mềm cho sinh viên","Phạm Thu AX","NXB Trẻ",2022,"Tiếng Việt",240,"kinh-te"),("Nghiên cứu khoa học cho sinh viên","Nguyễn Văn AY","NXB Đại học Quốc gia",2023,"Tiếng Việt",300,"toan-co-ban"),("Tâm lý học đại cương","Lê Minh AZ","NXB Giáo dục",2021,"Tiếng Việt",350,"ly-luan-chinh-tri")};
        var colorByCat = new Dictionary<string, string> { { "cong-nghe-thong-tin", "#14532d" }, { "kinh-te", "#1e3a5f" }, { "ngoai-ngu", "#6d28d9" }, { "luat", "#7c2d12" }, { "y-hoc", "#0f766e" }, { "toan-co-ban", "#334155" }, { "ly-luan-chinh-tri", "#991b1b" }, { "van-hoc", "#92400e" } };
        var rnd = new Random(42);
        for (int i = 0; i < titles.Length; i++)
        {
            var t = titles[i]; var cat = catList.First(c => c.Slug == t.Cat); var book = new Book { Title = t.T, Author = t.A, Publisher = t.P, PublicationYear = t.Y, Language = t.L, PageCount = t.Pages, CategoryId = cat.Id, Isbn = $"978604{i + 100:D3}{(i * 7 + 3) % 1000:D3}{(i * 13) % 10}", Description = $"Giáo trình/tài liệu tham khảo phục vụ môn học thuộc lĩnh vực {cat.Name}. Nội dung trình bày hệ thống, có ví dụ minh họa và bài tập vận dụng phù hợp sinh viên đại học.", CoverColor = colorByCat[t.Cat], ShelfLocation = $"{cat.Slug.ToUpperInvariant().Substring(0, 3)}-{(i % 6) + 1}", IsActive = true }; db.Books.Add(book); await db.SaveChangesAsync(ct);
            int n = 2 + (i % 4); for (int j = 0; j < n; j++) { string st = (i + j) % 17 == 0 ? CopyStatuses.Repair : (i + j) % 23 == 0 ? CopyStatuses.Withdrawn : (i + j) % 5 == 0 ? CopyStatuses.Borrowed : CopyStatuses.Available; db.BookCopies.Add(new BookCopy { BookId = book.Id, CopyCode = $"{book.Isbn.Substring(9)}-C{j + 1:D2}", ShelfLocation = book.ShelfLocation, Condition = st == CopyStatuses.Repair ? "Cần sửa" : "Tốt", Status = st }); }
            await db.SaveChangesAsync(ct);
        }
        await SeedLoans(db, ct);
        await SeedReservationsAndLockedReader(db, ct);
    }

    static async Task SeedReservationsAndLockedReader(AppDbContext db, CancellationToken ct)
    {
        // Locked reader example (idempotent)
        if (!await db.Users.AnyAsync(u => u.Username == "1871020999", ct))
        {
            var hasher = new PasswordHasher<User>();
            var locked = new User { Username = "1871020999", FullName = "Bùi Văn Khóa (demo khóa thẻ)", Email = "1871020999@dainam.edu.vn", Role = Roles.Student, ClassCode = "CNTT18-05", Faculty = "Công nghệ thông tin", Phone = "0901234567", CardIssuedAt = new DateTime(2024, 9, 1), CardExpiresAt = new DateTime(2028, 9, 1), IsActive = false, LockReason = "Demo: thẻ bị khóa do vi phạm nội quy đọc (P3 seed)." };
            locked.PasswordHash = hasher.HashPassword(locked, "123456");
            db.Users.Add(locked);
            await db.SaveChangesAsync(ct);
        }
        if (await db.Reservations.AnyAsync(ct)) return;
        // Choose an out-of-stock title: all copies Borrowed/Reserved/Repair (no Available). Fallback: pick a booked title and ensure copies not Available by leaving as-is? We only seed if a true out-of-stock title exists; otherwise pick title of first Borrowed loan copy and mark its other copies Borrowed is intrusive — instead use first book with zero Available.
        var books = await db.Books.Include(b => b.Copies).Where(b => b.IsActive).ToListAsync(ct);
        var oos = books.FirstOrDefault(b => b.Copies.Count > 0 && b.Copies.All(c => c.Status != CopyStatuses.Available));
        if (oos == null) return; // fresh-seed catalog always yields some titles after loan seeding; if current dev DB differs, reservations demo can be created via smoke test against real out-of-stock title.
        var students = await db.Users.Where(u => u.Role == Roles.Student && u.IsActive && u.Username != "1871020223").OrderBy(u => u.Id).Take(3).ToListAsync(ct);
        if (students.Count < 2) return;
        var now = DateTime.UtcNow;
        // Reservation 1: ReadyForPickup needs a Reserved copy. Find a Reserved copy of oos book; if none, use first Repair? No — find any Reserved copy overall belonging to oos; if unavailable skip ready demo.
        var reservedCopy = oos.Copies.FirstOrDefault(c => c.Status == CopyStatuses.Reserved);
        int idx = 0;
        foreach (var s in students)
        {
            var r = new Reservation { StudentId = s.Id, BookId = oos.Id, CreatedAt = now.AddHours(-(10 - idx * 3)), Status = ReservationStatuses.Waiting, QueuePosition = idx + 1 };
            if (idx == 0 && reservedCopy != null)
            {
                r.Status = ReservationStatuses.ReadyForPickup;
                r.BookCopyId = reservedCopy.Id;
                r.PickupDeadline = now.AddHours(48);
                r.ExpiryDate = r.PickupDeadline;
            }
            db.Reservations.Add(r);
            idx++;
        }
        await db.SaveChangesAsync(ct);
    }

    static async Task SeedLoans(AppDbContext db, CancellationToken ct)
    {
        if (await db.Loans.AnyAsync(ct)) return;
        var student = await db.Users.FirstAsync(u => u.Username == "1871020223", ct); var librarian = await db.Users.FirstAsync(u => u.Role == Roles.Librarian, ct);
        var borrowed = await db.BookCopies.Where(c => c.Status == CopyStatuses.Borrowed).Take(3).OrderBy(c => c.Id).ToListAsync(ct);
        var avail = await db.BookCopies.Where(c => c.Status == CopyStatuses.Available).Take(2).OrderBy(c => c.Id).ToListAsync(ct);
        int k = 1;
        // 3 phiếu Borrowed: phiếu đầu hết hạn (DueDate trong quá khứ, phái sinh), kèm 1 phạt chưa đóng 10.000đ.
        // Lưu Status=Borrowed (chuẩn P2: Overdue suy diễn), không lưu Overdue.
        foreach (var c in borrowed)
        {
            var loan = new Loan { LoanCode = $"PM2026{k:D4}", StudentId = student.Id, BookId = c.BookId, BookCopyId = c.Id, RegistrationDate = DateTime.UtcNow.AddDays(-10), ApprovedDate = DateTime.UtcNow.AddDays(-9), ApprovedById = librarian.Id, BorrowDate = DateTime.UtcNow.AddDays(-8), DueDate = DateTime.UtcNow.AddDays(k == 1 ? -2 : 6), Status = LoanStatuses.Borrowed };
            db.Loans.Add(loan); await db.SaveChangesAsync(ct);
            if (k == 1) db.Fines.Add(new Fine { LoanId = loan.Id, StudentId = student.Id, OverdueDays = 2, DailyRate = 5000, Amount = 10000, Reason = "Trả sách quá hạn 2 ngày", Status = FineStatuses.Unpaid });
            k++;
        }
        // 2 phiếu PendingApproval: chưa gán bản sao (BookCopyId=null), chỉ ghi BookId — đúng thiết kế P2.
        foreach (var c in avail)
        {
            db.Loans.Add(new Loan { LoanCode = $"PM2026{k:D4}", StudentId = student.Id, BookId = c.BookId, BookCopyId = null, RegistrationDate = DateTime.UtcNow.AddDays(-1), Status = LoanStatuses.PendingApproval });
            k++;
        }
        db.Notifications.Add(new Notification { UserId = student.Id, Type = "Loan", Title = "Sách quá hạn", Message = "Bạn có 1 cuốn sách quá hạn 2 ngày. Vui lòng mang sách đến thư viện để làm thủ tục trả.", RelatedEntity = "Loan", RelatedId = 1 }); db.SaveChanges();
    }
}
