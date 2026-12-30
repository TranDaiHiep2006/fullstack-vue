using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using LibrarySystem.Api.Data;
using LibrarySystem.Api.DTOs;
using LibrarySystem.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace LibrarySystem.Api.Controllers;

static class Helpers{
 public static UserDto ToDto(this User u,int active=0,int unpaidCount=0,decimal unpaidTotal=0)=>new(u.Id,u.Username,u.FullName,u.Email,u.Role,u.ClassCode,u.Faculty,u.Phone,u.CardIssuedAt,u.CardExpiresAt,u.IsActive,active,unpaidCount,unpaidTotal);
 public static BookListDto ToListDto(this Book b,string? cat)=>new(b.Id,b.Title,b.Author,b.Isbn,b.CategoryId,cat,b.Publisher,b.PublicationYear,b.Language,b.PageCount,b.CoverColor,b.ShelfLocation,b.Copies.Count,b.Copies.Count(c=>c.Status==CopyStatuses.Available),b.Copies.Any(c=>c.Status==CopyStatuses.Available));
 public static IActionResult Err(ControllerBase c,string code,string msg,int status=400)=>c.StatusCode(status,new ErrorResponse(code,msg));
}
public static class ValidCopies{
 public static readonly string[] Statuses={CopyStatuses.Available,CopyStatuses.Borrowed,CopyStatuses.Reserved,CopyStatuses.Repair,CopyStatuses.Lost,CopyStatuses.Damaged,CopyStatuses.Withdrawn};
}

[ApiController][Route("api/auth")]
public class AuthController(AppDbContext db,IConfiguration cfg):ControllerBase{
 [HttpPost("login")] public async Task<IActionResult> Login(LoginRequest r){
  var u=await db.Users.FirstOrDefaultAsync(x=>x.Username==r.Username);
  if(u==null||!u.IsActive||new PasswordHasher<User>().VerifyHashedPassword(u,u.PasswordHash,r.Password)==PasswordVerificationResult.Failed)
   return Helpers.Err(this,"INVALID_CREDENTIALS","Tên đăng nhập hoặc mật khẩu không đúng.",401);
  var key=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!)); var exp=DateTime.UtcNow.AddHours(double.TryParse(cfg["Jwt:ExpiryHours"],out var h)?h:8);
  var claims=new[]{new Claim(JwtRegisteredClaimNames.Sub,u.Id.ToString()),new Claim(ClaimTypes.NameIdentifier,u.Id.ToString()),new Claim(ClaimTypes.Name,u.Username),new Claim(ClaimTypes.Role,u.Role),new Claim("fullName",u.FullName)};
  var jwt=new JwtSecurityToken(cfg["Jwt:Issuer"],cfg["Jwt:Audience"],claims,expires:exp,signingCredentials:new SigningCredentials(key,SecurityAlgorithms.HmacSha256));
  int active=await db.Loans.CountAsync(l=>l.StudentId==u.Id&&(l.Status==LoanStatuses.Borrowed||l.Status==LoanStatuses.ApprovedWaitingPickup||l.Status==LoanStatuses.Overdue));
  var fines=await db.Fines.Where(f=>f.StudentId==u.Id&&f.Status==FineStatuses.Unpaid).ToListAsync();
  return Ok(new LoginResponse(new JwtSecurityTokenHandler().WriteToken(jwt),exp,u.ToDto(active,fines.Count,fines.Sum(f=>f.Amount))));
 }
 int CurrentId()=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
 [Authorize][HttpGet("me")] public async Task<IActionResult> Me(){
  var u=await db.Users.FindAsync(CurrentId()); if(u==null) return Helpers.Err(this,"NOT_FOUND","Không tìm thấy người dùng.",404);
  int active=await db.Loans.CountAsync(l=>l.StudentId==u.Id&&(l.Status==LoanStatuses.Borrowed||l.Status==LoanStatuses.ApprovedWaitingPickup||l.Status==LoanStatuses.Overdue));
  var fines=await db.Fines.Where(f=>f.StudentId==u.Id&&f.Status==FineStatuses.Unpaid).ToListAsync();
  return Ok(u.ToDto(active,fines.Count,fines.Sum(f=>f.Amount)));
 }
 [Authorize][HttpPost("change-password")] public async Task<IActionResult> Change(ChangePasswordRequest r){
  if(r.NewPassword.Length<6) return Helpers.Err(this,"VALIDATION_ERROR","Mật khẩu mới phải có ít nhất 6 ký tự.");
  var u=await db.Users.FindAsync(CurrentId()); if(u==null) return NotFound();
  if(new PasswordHasher<User>().VerifyHashedPassword(u,u.PasswordHash,r.CurrentPassword)==PasswordVerificationResult.Failed) return Helpers.Err(this,"INVALID_CREDENTIALS","Mật khẩu hiện tại không đúng.",401);
  u.PasswordHash=new PasswordHasher<User>().HashPassword(u,r.NewPassword); u.UpdatedAt=DateTime.UtcNow; await db.SaveChangesAsync(); return Ok(new{message="Đổi mật khẩu thành công."});
 }
}

[ApiController][Route("api/categories")]
public class CategoriesController(AppDbContext db):ControllerBase{
 [HttpGet] public async Task<IActionResult> Get(){ var r=await db.Categories.Where(c=>c.IsActive).Include(c=>c.Books).ThenInclude(b=>b.Copies).OrderBy(c=>c.DisplayOrder).Select(c=>new CategoryDto(c.Id,c.Name,c.Slug,c.Description,c.DisplayOrder,c.Books.Count(b=>b.IsActive),c.Books.Where(b=>b.IsActive).SelectMany(b=>b.Copies).Count())).ToListAsync(); return Ok(r); }
}

[ApiController][Route("api/books")]
[Authorize]
public class BooksController(AppDbContext db):ControllerBase{
 [AllowAnonymous][HttpGet] public async Task<IActionResult> List([FromQuery]string? keyword,[FromQuery]int? categoryId,[FromQuery]string? language,[FromQuery]string? availability,[FromQuery]int? year,[FromQuery]string? sort="title",[FromQuery]int page=1,[FromQuery]int pageSize=12){
  if(page<1)page=1; pageSize=Math.Clamp(pageSize,1,100);
  var q=db.Books.Where(b=>b.IsActive).Include(b=>b.Category).Include(b=>b.Copies).AsQueryable();
  if(!string.IsNullOrWhiteSpace(keyword)){ var k=keyword.Trim().ToLower(); q=q.Where(b=>b.Title.ToLower().Contains(k)||b.Author.ToLower().Contains(k)||b.Isbn.Contains(keyword)); }
  if(categoryId.HasValue) q=q.Where(b=>b.CategoryId==categoryId.Value);
  if(!string.IsNullOrWhiteSpace(language)) q=q.Where(b=>b.Language==language);
  if(year.HasValue) q=q.Where(b=>b.PublicationYear==year.Value);
  if(availability=="available") q=q.Where(b=>b.Copies.Any(c=>c.Status==CopyStatuses.Available));
  if(availability=="unavailable") q=q.Where(b=>!b.Copies.Any(c=>c.Status==CopyStatuses.Available));
  q=sort?.ToLowerInvariant() switch{"title_desc"=>q.OrderByDescending(b=>b.Title),"year_desc"=>q.OrderByDescending(b=>b.PublicationYear),"year_asc"=>q.OrderBy(b=>b.PublicationYear),"author"=>q.OrderBy(b=>b.Author),_=>q.OrderBy(b=>b.Title)};
  int total=await q.CountAsync(); var items=await q.Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
  return Ok(new PagedResult<BookListDto>(items.Select(b=>b.ToListDto(b.Category?.Name)).ToList(),total,page,pageSize,(int)Math.Ceiling(total/(double)pageSize)));
 }
 [AllowAnonymous][HttpGet("{id}")] public async Task<IActionResult> Detail(int id){
  var b=await db.Books.Include(x=>x.Category).Include(x=>x.Copies).FirstOrDefaultAsync(x=>x.Id==id&&x.IsActive); if(b==null) return Helpers.Err(this,"NOT_FOUND","Không tìm thấy đầu sách.",404);
  return Ok(new BookDetailDto(b.Id,b.Title,b.Author,b.Isbn,b.CategoryId,b.Category?.Name,b.Publisher,b.PublicationYear,b.Language,b.PageCount,b.Description,b.CoverColor,b.ShelfLocation,b.Copies.Count,b.Copies.Count(c=>c.Status==CopyStatuses.Available),b.Copies.Select(c=>new BookCopyDto(c.Id,c.BookId,c.CopyCode,c.ShelfLocation,c.Condition,c.Status)).ToList()));
 }
 string? Validate(BookCreateDto d){ if(!d.PublicationYear.HasValue||d.PublicationYear<1900||d.PublicationYear>2100) return "Năm xuất bản phải từ 1900 đến 2100."; if(string.IsNullOrWhiteSpace(d.Title)||d.Title.Length>300) return "Tiêu đề không hợp lệ."; return null; }
 [Authorize(Roles="Librarian,Admin")][HttpPost] public async Task<IActionResult> Create(BookCreateDto d){
  if(Validate(d) is string e) return Helpers.Err(this,"VALIDATION_ERROR",e);
  if(await db.Categories.FindAsync(d.CategoryId)==null) return Helpers.Err(this,"VALIDATION_ERROR","Danh mục không tồn tại.");
  if(await db.Books.AnyAsync(b=>b.Isbn==d.Isbn)) return Helpers.Err(this,"DUPLICATE_ISBN","ISBN đã tồn tại.");
  var b=new Book{Title=d.Title,Author=d.Author,Isbn=d.Isbn,CategoryId=d.CategoryId,Publisher=d.Publisher,PublicationYear=d.PublicationYear,Language=d.Language??"Tiếng Việt",PageCount=d.PageCount,Description=d.Description,CoverColor=d.CoverColor,ShelfLocation=d.ShelfLocation,IsActive=true}; db.Books.Add(b); await db.SaveChangesAsync(); return StatusCode(201,new BookListDto(b.Id,b.Title,b.Author,b.Isbn,b.CategoryId,null,b.Publisher,b.PublicationYear,b.Language,b.PageCount,b.CoverColor,b.ShelfLocation,0,0,false));
 }
 [Authorize(Roles="Librarian,Admin")][HttpPut("{id}")] public async Task<IActionResult> Update(int id,BookUpdateDto d){
  var b=await db.Books.FindAsync(id); if(b==null||!b.IsActive) return Helpers.Err(this,"NOT_FOUND","Không tìm thấy đầu sách.",404);
  if(!d.PublicationYear.HasValue||d.PublicationYear<1900||d.PublicationYear>2100) return Helpers.Err(this,"VALIDATION_ERROR","Năm xuất bản phải từ 1900 đến 2100.");
  if(await db.Books.AnyAsync(x=>x.Isbn==d.Isbn&&x.Id!=id)) return Helpers.Err(this,"DUPLICATE_ISBN","ISBN đã tồn tại.");
  b.Title=d.Title;b.Author=d.Author;b.Isbn=d.Isbn;b.CategoryId=d.CategoryId;b.Publisher=d.Publisher;b.PublicationYear=d.PublicationYear;b.Language=d.Language??b.Language;b.PageCount=d.PageCount;b.Description=d.Description;b.CoverColor=d.CoverColor;b.ShelfLocation=d.ShelfLocation;b.IsActive=d.IsActive;b.UpdatedAt=DateTime.UtcNow; await db.SaveChangesAsync(); return Ok(new{message="Đã cập nhật đầu sách."});
 }
 [Authorize(Roles="Admin")][HttpDelete("{id}")] public async Task<IActionResult> Delete(int id){
  var b=await db.Books.FindAsync(id); if(b==null) return Helpers.Err(this,"NOT_FOUND","Không tìm thấy đầu sách.",404);
  bool hasHistory=await db.Loans.AnyAsync(l=>db.BookCopies.Any(c=>c.BookId==id&&c.Id==l.BookCopyId));
  if(hasHistory){ b.IsActive=false; b.UpdatedAt=DateTime.UtcNow; } else { var copies=await db.BookCopies.Where(c=>c.BookId==id).ToListAsync(); db.BookCopies.RemoveRange(copies); db.Books.Remove(b); }
  await db.SaveChangesAsync(); return Ok(new{message=hasHistory?"Đã ngừng hiển thị đầu sách (soft-delete).":"Đã xóa đầu sách."});
 }
 [Authorize(Roles="Librarian,Admin")][HttpPost("{id}/copies")] public async Task<IActionResult> AddCopy(int id,CopyCreateDto d){
  if(await db.Books.FindAsync(id)==null) return Helpers.Err(this,"NOT_FOUND","Không tìm thấy đầu sách.",404);
  if(await db.BookCopies.AnyAsync(c=>c.CopyCode==d.CopyCode)) return Helpers.Err(this,"DUPLICATE_COPY_CODE","Mã bản sao đã tồn tại.");
  var st=d.Status??CopyStatuses.Available; if(!ValidCopies.Statuses.Contains(st)) return Helpers.Err(this,"VALIDATION_ERROR","Trạng thái bản sao không hợp lệ.");
  var c=new BookCopy{BookId=id,CopyCode=d.CopyCode,ShelfLocation=d.ShelfLocation,Condition=d.Condition??"Tốt",Status=st}; db.BookCopies.Add(c); await db.SaveChangesAsync(); return StatusCode(201,new BookCopyDto(c.Id,c.BookId,c.CopyCode,c.ShelfLocation,c.Condition,c.Status));
 }
}

[ApiController][Route("api/book-copies")][Authorize(Roles="Librarian,Admin")]
public class BookCopiesController(AppDbContext db):ControllerBase{
 [HttpPut("{id}")] public async Task<IActionResult> Update(int id,CopyUpdateDto d){ var c=await db.BookCopies.FindAsync(id); if(c==null) return Helpers.Err(this,"NOT_FOUND","Không tìm thấy bản sao.",404); if(d.Status!=null&&!ValidCopies.Statuses.Contains(d.Status)) return Helpers.Err(this,"VALIDATION_ERROR","Trạng thái không hợp lệ."); c.ShelfLocation=d.ShelfLocation??c.ShelfLocation; c.Condition=d.Condition??c.Condition; c.Status=d.Status??c.Status; await db.SaveChangesAsync(); return Ok(new BookCopyDto(c.Id,c.BookId,c.CopyCode,c.ShelfLocation,c.Condition,c.Status)); }
}

[ApiController][Route("api/dashboard")][Authorize(Roles="Librarian,Admin")]
public class DashboardController(AppDbContext db):ControllerBase{
 [HttpGet("summary")] public async Task<IActionResult> Summary(){
  var unpaid=await db.Fines.Where(f=>f.Status==FineStatuses.Unpaid).ToListAsync();
  return Ok(new DashboardDto(await db.Books.CountAsync(b=>b.IsActive),await db.BookCopies.CountAsync(),await db.BookCopies.CountAsync(c=>c.Status==CopyStatuses.Available),await db.Loans.CountAsync(l=>l.Status==LoanStatuses.Borrowed||l.Status==LoanStatuses.Overdue||l.Status==LoanStatuses.ApprovedWaitingPickup),await db.Loans.CountAsync(l=>l.Status==LoanStatuses.PendingApproval),await db.Loans.CountAsync(l=>l.Status==LoanStatuses.Overdue),unpaid.Count,unpaid.Sum(f=>f.Amount),await db.Users.CountAsync(u=>u.IsActive),await db.Categories.CountAsync(c=>c.IsActive)));
 }
}
