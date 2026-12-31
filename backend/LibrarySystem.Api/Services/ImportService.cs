using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LibrarySystem.Api.Services;

/// <summary>
/// Import Excel/CSV đầu sách + bản sao (P4).
/// Hành vi giao dịch (đã chọn cho demo): import các dòng HỢP LỆ, bỏ qua dòng lỗi và trả báo cáo chi tiết;
/// không tạo bản sao dở dang cho dòng sách lỗi. File tải lên không lưu trữ trên máy chủ.
/// </summary>
public class ImportService(AppDbContext db, LoanService loans)
{
    public const long MaxFileBytes = 5 * 1024 * 1024;
    public static readonly string[] Modes = { "CreateOnly", "UpdateByIsbn", "AddCopies" };
    public static readonly string[] Headers =
    {
        "Tiêu đề", "Tác giả", "ISBN", "Danh mục", "Nhà xuất bản", "Năm xuất bản", "Ngôn ngữ", "Số trang",
        "Mô tả", "Vị trí kệ", "Mã bản sao", "Số lượng bản sao", "Tình trạng bản sao", "Giá thay thế (VNĐ)"
    };

    // ---------- Template ----------
    public static byte[] BuildTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Danh sách sách");
        for (int i = 0; i < Headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = Headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#14532d");
            cell.Style.Font.FontColor = XLColor.White;
        }
        object[][] examples =
        {
            new object[] { "Giáo trình lập trình C#", "Nguyễn Văn A", "9786041000001", "Công nghệ thông tin", "NXB Giáo dục", 2023, "Tiếng Việt", 320, "Mô tả mẫu", "CNTT-1", "9786041000001-C01;9786041000001-C02", "", "Tốt", 80000 },
            new object[] { "Kinh tế vi mô (mẫu tạo tự động mã bản sao)", "Trần Thị B", "9786041000002", "Kinh tế", "NXB Thống kê", 2022, "Tiếng Việt", 280, "", "KT-2", "", 3, "Tốt", 70000 },
        };
        for (int r = 0; r < examples.Length; r++)
            for (int c = 0; c < Headers.Length; c++)
            {
                var v = examples[r][c];
                if (v == null || v.ToString() == "") continue;
                if (v is int n) ws.Cell(r + 2, c + 1).Value = n;
                else ws.Cell(r + 2, c + 1).Value = v.ToString();
            }
        ws.Columns().AdjustToContents();
        var notes = wb.Worksheets.Add("Hướng dẫn");
        string[] lines =
        {
            "HƯỚNG DẪN IMPORT SÁCH (P4)",
            "1. Mỗi dòng = 1 đầu sách. Các cột bắt buộc: Tiêu đề, Tác giả, ISBN, Danh mục (và Năm xuất bản khi tạo mới).",
            "2. Mã bản sao: nhập nhiều mã cách nhau bằng dấu ';' (hoặc để trống và điền Số lượng bản sao để hệ thống tự sinh mã theo ISBN).",
            "3. ISBN phải gồm 10 hoặc 13 ký tự số (có thể có dấu gạch ngang, sẽ được chuẩn hóa).",
            "4. Năm xuất bản từ 1900 đến 2100; Số trang là số nguyên dương.",
            "5. Danh mục phải tồn tại, hoặc bật tùy chọn 'Tạo danh mục mới nếu chưa có' khi xem trước.",
            "6. Chế độ nhập: CreateOnly = chỉ tạo đầu sách mới (an toàn mặc định); UpdateByIsbn = cập nhật đầu sách đã có theo ISBN; AddCopies = chỉ thêm bản sao cho ISBN đã có.",
            "7. Các dòng hợp lệ được nhập; dòng lỗi bị bỏ qua và liệt kê trong báo cáo kết quả. Không ghi đè dữ liệu cũ ở chế độ CreateOnly.",
            "8. File tối đa 5MB, định dạng .xlsx hoặc .csv (UTF-8).",
        };
        for (int i = 0; i < lines.Length; i++) notes.Cell(i + 1, 1).Value = lines[i];
        notes.Column(1).Width = 130;
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    // ---------- Đọc file ----------
    private sealed record RawRow(int Number, Dictionary<string, string> Cells);

    private static string Norm(string s)
    {
        var d = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in d)
        {
            if (ch == 'đ' || ch == 'Đ') { sb.Append('d'); continue; }
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(ch);
        }
        return sb.ToString().ToLowerInvariant().Trim();
    }

    private static string? Pick(Dictionary<string, string> cells, params string[] keys)
    {
        foreach (var k in keys) if (cells.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v)) return v.Trim();
        return null;
    }

    private static List<RawRow> ReadRows(Stream stream, string ext)
    {
        var rows = new List<RawRow>();
        if (ext.Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            using var sr = new StreamReader(stream, Encoding.UTF8);
            string[]? header = null;
            char sep = ',';
            int lineNo = 0;
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                lineNo++;
                if (lineNo == 1 && line.StartsWith("﻿")) line = line.TrimStart('﻿');
                if (lineNo == 1) sep = DetectSep(line);
                var parts = SplitCsv(line, sep);
                if (header == null) { header = parts.Select(Norm).ToArray(); continue; }
                if (parts.All(string.IsNullOrWhiteSpace)) continue;
                var cells = new Dictionary<string, string>();
                for (int i = 0; i < header.Length && i < parts.Length; i++) cells[header[i]] = parts[i].Trim();
                rows.Add(new RawRow(lineNo, cells));
            }
            return rows;
        }
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.FirstOrDefault(w => w.Name != "Hướng dẫn") ?? wb.Worksheet(1);
        var firstRow = ws.FirstRowUsed();
        if (firstRow == null) return rows;
        int headerRow = firstRow.RowNumber();
        var headers = new List<string>();
        int firstCol = ws.FirstColumnUsed().ColumnNumber();
        int lastCol = ws.LastColumnUsed().ColumnNumber();
        for (int c = firstCol; c <= lastCol; c++)
        {
            var v = ws.Cell(headerRow, c).GetString();
            headers.Add(Norm(v));
        }
        int lastRow = ws.LastRowUsed()?.RowNumber() ?? headerRow;
        for (int r = headerRow + 1; r <= lastRow; r++)
        {
            var cells = new Dictionary<string, string>();
            bool any = false;
            for (int i = 0; i < headers.Count; i++)
            {
                var v = ws.Cell(r, ws.FirstColumnUsed().ColumnNumber() + i).GetString()?.Trim() ?? "";
                if (v != "") any = true;
                cells[headers[i]] = v;
            }
            if (any) rows.Add(new RawRow(r, cells));
        }
        return rows;
    }

    private static string[] SplitCsv(string line, char sep)
    {
        var result = new List<string>(); var cur = new StringBuilder(); bool inQ = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch == '"') { if (inQ && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; } else inQ = !inQ; }
            else if (ch == sep && !inQ) { result.Add(cur.ToString()); cur.Clear(); }
            else cur.Append(ch);
        }
        result.Add(cur.ToString());
        return result.ToArray();
    }

    private static char DetectSep(string line)
    {
        bool inQ = false; int semis = 0, commas = 0;
        foreach (var ch in line) { if (ch == '"') inQ = !inQ; else if (!inQ && ch == ';') semis++; else if (!inQ && ch == ',') commas++; }
        return semis > commas ? ';' : ',';
    }

    // ---------- Phân tích + validate ----------
    private sealed class Parsed
    {
        public required RawRow Raw;
        public string? Title, Author, Isbn, Category, Publisher, Language, Description, Shelf, CopyCodesRaw, Condition;
        public int? Year, Pages, Qty;
        public decimal? Price;
        public List<string> CopyCodes = new();
        public List<ImportFieldErrorDto> Errors = new();
        public List<string> Warnings = new();
        public string Action = "Error";
    }

    private static bool ValidIsbn(string isbn)
    {
        var s = isbn.Replace("-", "").Replace(" ", "");
        if (s.Length == 13) return s.All(char.IsDigit);
        if (s.Length == 10) return s.Take(9).All(char.IsDigit) && (char.IsDigit(s[9]) || s[9] is 'X' or 'x');
        return false;
    }

    public static string NormalizeIsbn(string isbn) => isbn.Replace("-", "").Replace(" ", "").Trim();

    private async Task<List<Parsed>> ParseAndValidateAsync(Stream stream, string ext, string mode, bool createCategory, CancellationToken ct)
    {
        stream.Position = 0;
        var rawRows = ReadRows(stream, ext);
        var parsed = new List<Parsed>();
        var existingIsbn = (await db.Books.Select(b => b.Isbn).ToListAsync(ct)).Select(NormalizeIsbn).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingCopy = (await db.BookCopies.Select(c => c.CopyCode).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var catNames = (await db.Categories.Select(c => c.Name).ToListAsync(ct)).Select(Norm).ToHashSet();
        var seenIsbn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenCopy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var newCats = new HashSet<string>();

        foreach (var raw in rawRows)
        {
            var c = raw.Cells;
            var p = new Parsed { Raw = raw };
            string? G(params string[] keys) => Pick(c, keys.Select(Norm).ToArray());
            p.Title = G("tieu de", "title", "ten sach");
            p.Author = G("tac gia", "author");
            var isbnRaw = G("isbn", "ma isbn");
            p.Isbn = isbnRaw == null ? null : NormalizeIsbn(isbnRaw);
            p.Category = G("danh muc", "category", "the loai");
            p.Publisher = G("nha xuat ban", "publisher");
            p.Language = G("ngon ngu", "language") ?? "Tiếng Việt";
            p.Description = G("mo ta", "description");
            p.Shelf = G("vi tri ke", "shelf", "vi tri");
            p.CopyCodesRaw = G("ma ban sao", "copy codes", "copycodes", "ma vach");
            p.Condition = G("tinh trang ban sao", "tinh trang", "condition") ?? "Tốt";
            var yearRaw = G("nam xuat ban", "nam", "year");
            var pagesRaw = G("so trang", "pages", "page count");
            var qtyRaw = G("so luong ban sao", "so luong", "quantity", "copy quantity");
            var priceRaw = G("gia thay the (vnd)", "gia thay the", "replacement price", "gia");
            if (yearRaw != null && int.TryParse(yearRaw, out var y)) p.Year = y; else if (yearRaw != null) p.Errors.Add(new("PublicationYear", "Năm xuất bản phải là số nguyên."));
            if (pagesRaw != null && int.TryParse(pagesRaw, out var pg)) p.Pages = pg; else if (pagesRaw != null) p.Errors.Add(new("PageCount", "Số trang phải là số nguyên."));
            if (qtyRaw != null && int.TryParse(qtyRaw, out var q)) p.Qty = q; else if (qtyRaw != null) p.Errors.Add(new("CopyQuantity", "Số lượng bản sao phải là số nguyên."));
            if (priceRaw != null && decimal.TryParse(priceRaw.Replace(".", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var pr)) p.Price = pr;
            else if (priceRaw != null && decimal.TryParse(priceRaw, out var pr2)) p.Price = pr2;
            else if (priceRaw != null) p.Errors.Add(new("ReplacementPrice", "Giá thay thế phải là số tiền hợp lệ."));

            bool isAddCopies = mode == "AddCopies";
            if (!isAddCopies)
            {
                if (string.IsNullOrWhiteSpace(p.Title)) p.Errors.Add(new("Title", "Tiêu đề là bắt buộc."));
                if (string.IsNullOrWhiteSpace(p.Author)) p.Errors.Add(new("Author", "Tác giả là bắt buộc."));
                if (!p.Year.HasValue && yearRaw != null) { /* đã báo ở trên */ }
                else if (!p.Year.HasValue) p.Errors.Add(new("PublicationYear", "Năm xuất bản là bắt buộc khi tạo/cập nhật đầu sách."));
            }
            if (string.IsNullOrWhiteSpace(p.Isbn)) p.Errors.Add(new("Isbn", "ISBN là bắt buộc."));
            else if (!ValidIsbn(p.Isbn)) p.Errors.Add(new("Isbn", "ISBN phải gồm 10 hoặc 13 ký tự (số, có thể kèm dấu gạch ngang)."));
            if (!isAddCopies && string.IsNullOrWhiteSpace(p.Category)) p.Errors.Add(new("Category", "Danh mục là bắt buộc."));
            if (p.Year.HasValue && (p.Year < 1900 || p.Year > 2100)) p.Errors.Add(new("PublicationYear", "Năm xuất bản phải từ 1900 đến 2100."));
            if (p.Pages.HasValue && p.Pages <= 0) p.Errors.Add(new("PageCount", "Số trang phải là số nguyên dương."));
            if (p.Qty.HasValue && p.Qty <= 0) p.Errors.Add(new("CopyQuantity", "Số lượng bản sao phải là số nguyên dương."));
            if (p.Price.HasValue && p.Price < 0) p.Errors.Add(new("ReplacementPrice", "Giá thay thế không được âm."));

            // Danh mục
            if (!string.IsNullOrWhiteSpace(p.Category) && !catNames.Contains(Norm(p.Category)))
            {
                if (createCategory) { if (newCats.Add(Norm(p.Category))) p.Warnings.Add($"Danh mục “{p.Category}” sẽ được tạo mới."); }
                else p.Errors.Add(new("Category", $"Danh mục “{p.Category}” không tồn tại. Hãy chọn danh mục đã có hoặc bật tạo danh mục mới."));
            }

            // ISBN trùng trong file / trong DB theo chế độ
            bool isbnInDb = p.Isbn != null && existingIsbn.Contains(p.Isbn);
            if (p.Isbn != null && !seenIsbn.Add(p.Isbn)) p.Errors.Add(new("Isbn", "Trùng ISBN với dòng khác trong cùng file."));
            if (isbnInDb && mode == "CreateOnly") p.Errors.Add(new("Isbn", "ISBN đã tồn tại trong cơ sở dữ liệu (chế độ chỉ tạo mới)."));
            if (!isbnInDb && mode == "AddCopies") p.Errors.Add(new("Isbn", "Không tìm thấy đầu sách có ISBN này để thêm bản sao."));
            if (!isbnInDb && mode == "UpdateByIsbn") p.Warnings.Add("ISBN chưa có trong cơ sở dữ liệu — dòng này sẽ tạo đầu sách mới.");

            // Mã bản sao
            if (!string.IsNullOrWhiteSpace(p.CopyCodesRaw))
                p.CopyCodes = p.CopyCodesRaw.Split(new[] { ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            if (p.CopyCodes.Count == 0 && p.Qty.HasValue && p.Isbn != null)
            {
                int n = 1;
                while (p.CopyCodes.Count < p.Qty.Value)
                {
                    var code = $"{p.Isbn}-C{n:D2}"; n++;
                    if (existingCopy.Contains(code) || seenCopy.Contains(code)) continue;
                    p.CopyCodes.Add(code);
                }
                p.Warnings.Add($"Sẽ tự sinh {p.CopyCodes.Count} mã bản sao theo ISBN.");
            }
            if (mode == "AddCopies" && p.CopyCodes.Count == 0) p.Errors.Add(new("CopyCodes", "Chế độ thêm bản sao yêu cầu Mã bản sao hoặc Số lượng bản sao."));
            foreach (var code in p.CopyCodes)
            {
                if (!seenCopy.Add(code)) p.Errors.Add(new("CopyCodes", $"Mã bản sao “{code}” bị trùng trong file."));
                else if (existingCopy.Contains(code)) p.Errors.Add(new("CopyCodes", $"Mã bản sao “{code}” đã tồn tại trong cơ sở dữ liệu."));
            }

            p.Action = p.Errors.Count > 0 ? "Error"
                : mode == "AddCopies" ? "AddCopies"
                : isbnInDb && mode == "UpdateByIsbn" ? "UpdateTitle"
                : "CreateTitle";
            parsed.Add(p);
        }
        return parsed;
    }

    private static ImportRowDto ToDto(Parsed p) => new(
        p.Raw.Number, p.Title, p.Author, p.Isbn, p.Category, p.Publisher, p.Year, p.Language,
        p.Pages, p.Description, p.Shelf, p.CopyCodesRaw, p.Qty, p.Condition, p.Price,
        p.Errors.Count > 0 ? "Invalid" : "Valid", p.Action, p.Errors, p.Warnings);

    public async Task<ImportPreviewDto> PreviewAsync(Stream stream, string ext, string fileName, string mode, bool createCategory, CancellationToken ct)
    {
        var parsed = await ParseAndValidateAsync(stream, ext, mode, createCategory, ct);
        var valid = parsed.Where(p => p.Errors.Count == 0).ToList();
        return new ImportPreviewDto(mode, fileName, parsed.Count, valid.Count, parsed.Count - valid.Count,
            valid.Count(p => p.Action == "CreateTitle"), valid.Count(p => p.Action == "UpdateTitle"),
            valid.Count(p => p.Action == "AddCopies"),
            valid.Select(p => p.Category).Where(x => x != null).Distinct(StringComparer.OrdinalIgnoreCase)
                .Count(cn => createCategory && !db.Categories.Any(x => x.Name == cn)),
            parsed.Select(ToDto).ToList());
    }

    public static string Slugify(string name)
    {
        var s = Norm(name).Replace("đ", "d");
        s = Regex.Replace(s, "[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(s) ? "danh-muc-" + Guid.NewGuid().ToString("N")[..6] : s;
    }

    /// <summary>Nhập các dòng hợp lệ, bỏ qua dòng lỗi (đã ghi rõ ở UI). Trả báo cáo kết quả.</summary>
    public async Task<ImportResultDto> CommitAsync(Stream stream, string ext, string fileName, string mode, bool createCategory, int actorId, CancellationToken ct)
    {
        var parsed = await ParseAndValidateAsync(stream, ext, mode, createCategory, ct);
        var valid = parsed.Where(p => p.Errors.Count == 0).ToList();
        int createdTitles = 0, updatedTitles = 0, createdCopies = 0, createdCats = 0;
        var touchedBookIds = new List<int>();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var catList = await db.Categories.ToListAsync(ct);
        Category GetCat(string name)
        {
            var found = catList.FirstOrDefault(x => Norm(x.Name) == Norm(name));
            if (found != null) return found;
            var slug = Slugify(name); var baseSlug = slug; int k = 2;
            while (catList.Any(x => x.Slug == slug)) slug = $"{baseSlug}-{k++}";
            found = new Category { Name = name.Trim(), Slug = slug, Description = name.Trim(), DisplayOrder = catList.Count + 1, IsActive = true };
            db.Categories.Add(found); catList.Add(found); createdCats++;
            return found;
        }

        foreach (var p in valid)
        {
            Book? book = null;
            if (p.Action is "UpdateTitle" or "AddCopies")
                book = await db.Books.FirstOrDefaultAsync(b => b.Isbn == p.Isbn, ct);
            if (p.Action == "CreateTitle" || (p.Action == "UpdateTitle" && book == null))
            {
                var cat = GetCat(p.Category!);
                book = new Book
                {
                    Title = p.Title!.Trim(), Author = p.Author!.Trim(), Isbn = p.Isbn!,
                    CategoryId = cat.Id, Publisher = p.Publisher, PublicationYear = p.Year,
                    Language = p.Language ?? "Tiếng Việt", PageCount = p.Pages, Description = p.Description,
                    ShelfLocation = p.Shelf, ReplacementPrice = p.Price, IsActive = true,
                    CoverColor = "#334155",
                };
                db.Books.Add(book);
                await db.SaveChangesAsync(ct); // lấy Id cho bản sao (Save trong tx)
                createdTitles++;
            }
            else if (p.Action == "UpdateTitle" && book != null)
            {
                if (!string.IsNullOrWhiteSpace(p.Title)) book.Title = p.Title!.Trim();
                if (!string.IsNullOrWhiteSpace(p.Author)) book.Author = p.Author!.Trim();
                if (!string.IsNullOrWhiteSpace(p.Category)) book.CategoryId = GetCat(p.Category!).Id;
                book.Publisher = p.Publisher ?? book.Publisher;
                book.PublicationYear = p.Year ?? book.PublicationYear;
                book.Language = p.Language ?? book.Language;
                book.PageCount = p.Pages ?? book.PageCount;
                book.Description = p.Description ?? book.Description;
                book.ShelfLocation = p.Shelf ?? book.ShelfLocation;
                book.ReplacementPrice = p.Price ?? book.ReplacementPrice;
                book.UpdatedAt = DateTime.UtcNow;
                updatedTitles++;
            }
            if (book == null) continue;
            foreach (var code in p.CopyCodes)
            {
                db.BookCopies.Add(new BookCopy
                {
                    BookId = book.Id, CopyCode = code, ShelfLocation = p.Shelf ?? book.ShelfLocation,
                    Condition = string.IsNullOrWhiteSpace(p.Condition) ? "Tốt" : p.Condition!.Trim(),
                    Status = CopyStatuses.Available,
                });
                createdCopies++;
                touchedBookIds.Add(book.Id);
            }
        }
        await db.SaveChangesAsync(ct);
        // Bản sao mới về kệ: ưu tiên FIFO cho lượt đặt trước đang chờ.
        foreach (var bookId in touchedBookIds.Distinct())
            await loans.AssignAvailableCopiesToQueueAsync(bookId, actorId, ct);
        LoanService.AddAudit(db, actorId, "BookImport", "Book", null,
            $"Import {fileName} ({mode}): tạo {createdTitles} đầu sách, cập nhật {updatedTitles}, thêm {createdCopies} bản sao, tạo {createdCats} danh mục, bỏ qua {parsed.Count - valid.Count} dòng lỗi.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new ImportResultDto(mode, fileName, parsed.Count, createdTitles, updatedTitles, createdCopies, createdCats,
            parsed.Count - valid.Count, parsed.Where(p => p.Errors.Count > 0).Select(ToDto).ToList());
    }

    /// <summary>Báo cáo lỗi import tải xuống (CSV UTF-8 có BOM cho Excel).</summary>
    public static byte[] ErrorsToCsv(List<ImportRowDto> errors)
    {
        var sb = new StringBuilder();
        sb.Append("﻿Dòng;Trường;Lỗi\r\n");
        foreach (var e in errors)
            foreach (var err in e.Errors)
                sb.Append($"{e.RowNumber};{Csv(err.Field)};{Csv(err.Message)}\r\n");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private static string Csv(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
}
