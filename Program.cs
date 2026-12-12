using System.Security.Claims;
using CondoCare.Hubs;
using CondoCare.Jobs;
using CondoCare.Models;
using CondoCare.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// MVC. Every action requires a logged-in user unless it is marked [AllowAnonymous],
// and every POST is checked for an anti-forgery token (Section 8.4).
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AuthorizeFilter(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build()));
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

// File-based SQL Server Express (LocalDB) database stored in the project folder.
string connectionString = builder.Configuration.GetConnectionString("DB")!
    .Replace("|DataDirectory|", builder.Environment.ContentRootPath);
builder.Services.AddDbContext<CondoCareContext>(options => options.UseSqlServer(connectionString));

// Manual cookie authentication (no ASP.NET Core Identity, AR-06).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "CondoCare.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(2);
        options.SlidingExpiration = true;

        // Sign out a user whose account was deactivated or deleted after they logged in.
        options.Events.OnValidatePrincipal = async context =>
        {
            int id = context.Principal!.GetUserId();
            var db = context.HttpContext.RequestServices.GetRequiredService<CondoCareContext>();
            var user = await db.Users.AsNoTracking().Where(u => u.UserId == id)
                .Select(u => new { u.Status, u.Role }).FirstOrDefaultAsync();
            if (user == null || user.Status != "Active" || user.Role != context.Principal!.FindFirstValue(ClaimTypes.Role))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddMemoryCache();
builder.Services.AddHttpClient();
builder.Services.AddSignalR();

// Application services.
builder.Services.AddSingleton<LoginProtectionService>();
builder.Services.AddSingleton<QrService>();
builder.Services.AddSingleton<PdfService>();
builder.Services.AddSingleton<EmailService>();
builder.Services.AddSingleton<PaymentService>();
builder.Services.AddSingleton<NotificationService>();
builder.Services.AddScoped<RecaptchaService>();
builder.Services.AddScoped<UploadService>();
builder.Services.AddScoped<MessageService>();
builder.Services.AddScoped<BookingPassService>();
builder.Services.AddScoped<InvoiceService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<ImportService>();
builder.Services.AddScoped<ReportService>();

// Background jobs (AF-8, AF-12, FR-11.6).
builder.Services.AddHostedService<BookingReminderJob>();
builder.Services.AddHostedService<RentalExpiryJob>();
builder.Services.AddHostedService<OverdueFlagJob>();

var app = builder.Build();

// "dotnet run -- --seed" applies migrations, inserts the sample data and exits.
if (args.Contains("--seed"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CondoCareContext>();
    db.Database.Migrate();
    SeedData.Seed(db, app.Environment);
    Console.WriteLine("Database migrated and seeded.");
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// Uploaded photos are added at run time, so they are served by the static file middleware.
app.UseStaticFiles();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<ChatHub>("/hubs/chat");
app.MapHub<NotificationHub>("/hubs/notify");

app.Run();
