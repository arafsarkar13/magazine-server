using MagazineServer.Data;
using MagazineServer.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddHttpClient();
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default"), s => s.EnableRetryOnFailure()));

// Login keys are kept in the database, so users stay logged in on Vercel.
builder.Services.AddDataProtection().PersistKeysToDbContext<AppDbContext>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.SameSite = SameSiteMode.Lax;
        // Return status codes instead of redirecting to a login page.
        o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
    });

var app = builder.Build();

// Local testing only: serve the client folder so both run on one address.
var clientPath = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "magazine-client"));
if (app.Environment.IsDevelopment() && Directory.Exists(clientPath))
{
    var files = new PhysicalFileProvider(clientPath);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
}

// Create the tables and the first admin on startup.
// A database problem must not kill the whole app: log it loudly and keep serving,
// so /api/health still answers and the real error shows in the host logs.
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    var email = app.Configuration["AdminEmail"]?.Trim().ToLower();
    var password = app.Configuration["AdminPassword"];
    if (!string.IsNullOrEmpty(email) && !string.IsNullOrEmpty(password) && !db.Users.Any(u => u.Role == "Admin"))
    {
        var admin = new User { Name = "Admin", Email = email, Role = "Admin" };
        admin.PasswordHash = new PasswordHasher<User>().HashPassword(admin, password);
        db.Users.Add(admin);
        db.SaveChanges();
    }
}
catch (Exception ex)
{
    app.Logger.LogCritical(ex, "Startup database migration failed");
    Console.Error.WriteLine("STARTUP DATABASE ERROR: " + ex);
}

// Never leak stack traces: unexpected errors become a friendly JSON message.
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Unhandled error for {Path}", ctx.Request.Path);
        if (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = 500;
            ctx.Response.ContentType = "application/json";
            // TEMP DEBUG: show the real error while we fix the Vercel deployment.
            await ctx.Response.WriteAsJsonAsync(new { error = "Something went wrong. Please try again.", debug = ex.GetType().Name + ": " + ex.Message });
        }
    }
});

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/api/health", () => new { status = "ok" });
app.Run();
