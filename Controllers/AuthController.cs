using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using MagazineServer.Data;
using MagazineServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db) : ControllerBase
{
    public record RegisterInput(string Name, string Email, string Password);
    public record LoginInput(string Email, string Password);
    readonly PasswordHasher<User> hasher = new();

    // After this many wrong passwords the account is locked for a while.
    const int MaxFailedLogins = 5;
    static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterInput input)
    {
        var email = input.Email.Trim().ToLower();
        if (!email.Contains('@') || input.Password.Length < 8) return BadRequest("Enter a valid email and a password of 8+ characters.");
        if (await db.Users.AnyAsync(u => u.Email == email)) return BadRequest("This email is already registered.");
        var user = new User { Name = input.Name.Trim(), Email = email };
        user.PasswordHash = hasher.HashPassword(user, input.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await SignIn(user);
        return Ok();
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginInput input)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == input.Email.Trim().ToLower());
        if (user == null) return BadRequest("Wrong email or password.");

        if (user.LockedUntil > DateTime.UtcNow)
        {
            var minutes = (int)Math.Ceiling((user.LockedUntil.Value - DateTime.UtcNow).TotalMinutes);
            return BadRequest($"Too many failed attempts. Try again in {minutes} minute{(minutes == 1 ? "" : "s")}.");
        }

        if (hasher.VerifyHashedPassword(user, user.PasswordHash, input.Password) == PasswordVerificationResult.Failed)
        {
            user.FailedLogins++;
            if (user.FailedLogins >= MaxFailedLogins)
            {
                user.LockedUntil = DateTime.UtcNow + LockTime;
                user.FailedLogins = 0;
            }
            await db.SaveChangesAsync();
            return BadRequest("Wrong email or password.");
        }

        if (user.FailedLogins != 0 || user.LockedUntil != null)
        {
            user.FailedLogins = 0;
            user.LockedUntil = null;
            await db.SaveChangesAsync();
        }
        await SignIn(user);
        return Ok();
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout() { await HttpContext.SignOutAsync(); return NoContent(); }

    [HttpGet("me"), Authorize]
    public IActionResult Me() => Ok(new { id = User.Id(), name = User.Identity!.Name, role = User.FindFirstValue(ClaimTypes.Role) });

    Task SignIn(User u)
    {
        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()), new Claim(ClaimTypes.Name, u.Name), new Claim(ClaimTypes.Role, u.Role) };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return HttpContext.SignInAsync(new ClaimsPrincipal(identity));
    }
}
