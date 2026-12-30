using System.Text;
using LibrarySystem.Api.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
var conn = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(conn)) throw new InvalidOperationException("Thiếu ConnectionStrings:DefaultConnection. Hãy đặt trong appsettings.Development.json (đã gitignore) hoặc biến môi trường ConnectionStrings__DefaultConnection.");
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(conn));
builder.Services.AddControllers().AddJsonOptions(o=>o.JsonSerializerOptions.PropertyNamingPolicy=null);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o=>{
 o.SwaggerDoc("v1",new OpenApiInfo{Title="Library System API",Version="v1",Description="Thư viện Đại học Đại Nam — P1 book catalog"});
 o.AddSecurityDefinition("Bearer",new OpenApiSecurityScheme{Name="Authorization",Type=SecuritySchemeType.Http,Scheme="bearer",BearerFormat="JWT",In=ParameterLocation.Header,Description="Nhập JWT token"});
 o.AddSecurityRequirement(new OpenApiSecurityRequirement{{new OpenApiSecurityScheme{Reference=new OpenApiReference{Type=ReferenceType.SecurityScheme,Id="Bearer"}},Array.Empty<string>()}});
});
var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key (đặt trong appsettings.Development.json đã gitignore hoặc biến môi trường Jwt__Key).");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o=>{
 o.TokenValidationParameters=new TokenValidationParameters{ValidateIssuer=true,ValidateAudience=true,ValidateLifetime=true,ValidateIssuerSigningKey=true,IssuerSigningKey=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),ValidIssuer=builder.Configuration["Jwt:Issuer"],ValidAudience=builder.Configuration["Jwt:Audience"],ClockSkew=TimeSpan.FromMinutes(1)};
 o.Events=new JwtBearerEvents{OnChallenge=c=>{c.HandleResponse(); c.Response.StatusCode=401; c.Response.ContentType="application/json"; return c.Response.WriteAsync("{\"code\":\"UNAUTHORIZED\",\"message\":\"Phiên đăng nhập đã hết hạn hoặc chưa đăng nhập.\"}");},OnForbidden=c=>{c.Response.StatusCode=403; c.Response.ContentType="application/json"; return c.Response.WriteAsync("{\"code\":\"FORBIDDEN\",\"message\":\"Bạn không có quyền thực hiện thao tác này.\"}");}};
});
builder.Services.AddAuthorization();
builder.Services.AddCors(o=>o.AddPolicy("frontend",p=>p.WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()??new[]{"http://localhost:5173"}).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseSwagger(); if(app.Environment.IsDevelopment()) app.UseSwaggerUI();
app.UseCors("frontend");
app.UseMiddleware<ErrorMiddleware>();
app.UseAuthentication(); app.UseAuthorization();
app.MapControllers(); app.MapGet("/api/health",()=>Results.Ok(new{status="ok",time=DateTime.UtcNow}));

using (var scope=app.Services.CreateScope()){
 var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
 await db.Database.MigrateAsync();
 await SeedData.SeedAsync(db);
}
app.Run();

class ErrorMiddleware(RequestDelegate next){
 public async Task InvokeAsync(HttpContext ctx){
  try{ await next(ctx); }
  catch(Exception ex){ ctx.Response.StatusCode=500; ctx.Response.ContentType="application/json"; await ctx.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(new{code="INTERNAL_ERROR",message="Đã xảy ra lỗi máy chủ. "+ex.Message})); }
 }
}
