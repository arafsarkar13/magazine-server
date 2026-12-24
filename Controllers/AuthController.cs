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

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterInput input)
    {
        var email = input.Email.Trim().ToLower();
        if (!email.Contains('@') || input.Password.Length < 6) return BadRequest("Enter a valid email and a password of 6+ characters.");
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
        if (user == null || hasher.VerifyHashedPassword(user, user.PasswordHash, input.Password) == PasswordVerificationResult.Failed)
            return BadRequest("Wrong email or password.");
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
