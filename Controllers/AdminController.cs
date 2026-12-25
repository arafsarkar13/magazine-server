using Microsoft.AspNetCore.Identity;
using MagazineServer.Data;
using MagazineServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController(AppDbContext db) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<IActionResult> Categories() => Ok(await db.Categories.OrderBy(c => c.Name).ToListAsync());

    [HttpPost("categories")]
    public Task<IActionResult> AddCategory(Category input) { input.Id = 0; db.Categories.Add(input); return Save(); }

    [HttpPut("categories/{id:int}")]
    public async Task<IActionResult> EditCategory(int id, Category input)
    {
        var old = await db.Categories.FindAsync(id);
        if (old == null) return NotFound();
        old.Name = input.Name;
        return await Save();
    }

    [HttpDelete("categories/{id:int}")]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var old = await db.Categories.FindAsync(id);
        if (old == null) return NotFound();
        db.Categories.Remove(old);
        return await Save();
    }

    [HttpPost("magazines")]
    public Task<IActionResult> AddMagazine(Magazine input) { input.Id = 0; db.Magazines.Add(input); return Save(); }

    [HttpPut("magazines/{id:int}")]
    public async Task<IActionResult> EditMagazine(int id, Magazine input)
    {
        var old = await db.Magazines.FindAsync(id);
        if (old == null) return NotFound();
        old.Title = input.Title; old.Publisher = input.Publisher; old.Description = input.Description; old.CategoryId = input.CategoryId;
        return await Save();
    }

    [HttpDelete("magazines/{id:int}")]
    public async Task<IActionResult> DeleteMagazine(int id)
    {
        var old = await db.Magazines.FindAsync(id);
        if (old == null) return NotFound();
        db.Magazines.Remove(old);
        return await Save();
    }

    [HttpPost("issues")]
    public Task<IActionResult> AddIssue(Issue input) { input.Id = 0; db.Issues.Add(input); return Save(); }

    [HttpPut("issues/{id:int}")]
    public async Task<IActionResult> EditIssue(int id, Issue input)
    {
        var old = await db.Issues.FindAsync(id);
        if (old == null) return NotFound();
        old.MagazineId = input.MagazineId; old.Title = input.Title; old.Price = input.Price; old.PublishedOn = input.PublishedOn;
        return await Save();
    }

    [HttpDelete("issues/{id:int}")]
    public async Task<IActionResult> DeleteIssue(int id)
    {
        var old = await db.Issues.FindAsync(id);
        if (old == null) return NotFound();
        db.Issues.Remove(old);
        return await Save();
    }

    async Task<IActionResult> Save()
    {
        try { await db.SaveChangesAsync(); return NoContent(); }
        catch (DbUpdateException) { return BadRequest("Not saved. Check the values. A record that is in use cannot be deleted."); }
    }

    [HttpPut("issues/{id:int}/file/{kind}")]
    public async Task<IActionResult> Upload(int id, string kind, IFormFile file)
    {
        var issue = await db.Issues.FindAsync(id);
        if (issue == null) return NotFound();
        if (file.Length > 4_000_000) return BadRequest("The file must be under 4 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        var data = stream.ToArray();
        var isPdf = data.Length > 4 && data[0] == '%' && data[1] == 'P';
        var isImage = data.Length > 4 && (data[0] == 0x89 || data[0] == 0xFF);
        if (kind == "cover" && isImage) issue.Cover = data;
        else if (kind == "sample" && isPdf) issue.SamplePdf = data;
        else if (kind == "full" && isPdf) issue.FullPdf = data;
        else return BadRequest("Use JPG or PNG for covers and PDF for pages.");
        return await Save();
    }

    public record UserInput(string Name, string Role);

    [HttpGet("users")]
    public async Task<IActionResult> Users(int page = 1, int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = db.Users.OrderBy(u => u.Name);
        var total = await q.CountAsync();
        var items = await q.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new { u.Id, u.Name, u.Email, u.Role }).ToListAsync();
        return Ok(new { items, total, page, pageSize, pageCount = (int)Math.Ceiling(total / (double)pageSize) });
    }

    public record NewUser(string Name, string Email, string Password, string Role);

    [HttpPost("users")]
    public async Task<IActionResult> AddUser(NewUser input)
    {
        if (input.Password.Length < 8 || (input.Role != "Admin" && input.Role != "Customer")) return BadRequest("Use an 8+ character password and the role Admin or Customer.");
        var user = new User { Name = input.Name, Email = input.Email.Trim().ToLower(), Role = input.Role };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, input.Password);
        db.Users.Add(user);
        return await Save();
    }

    [HttpPut("users/{id:int}")]
    public async Task<IActionResult> EditUser(int id, UserInput input)
    {
        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        if (id == User.Id() || (input.Role != "Admin" && input.Role != "Customer")) return BadRequest("Role must be Admin or Customer, and you cannot edit yourself.");
        user.Name = input.Name;
        user.Role = input.Role;
        return await Save();
    }

    [HttpDelete("users/{id:int}")]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user == null || id == User.Id()) return BadRequest("This user cannot be deleted.");
        db.Users.Remove(user);
        return await Save();
    }

    [HttpGet("reports/sales")]
    public async Task<IActionResult> Sales()
    {
        var rows = await (from i in db.OrderItems join o in db.Orders on i.OrderId equals o.Id
                          where o.Status == "Paid"
                          let magazineId = i.IssueId != null ? db.Issues.Where(s => s.Id == i.IssueId).Select(s => s.MagazineId).FirstOrDefault() : (int?)null
                          select new { i.Price, i.IsSubscription, o.PaidAt, Magazine = db.Magazines.Where(m => m.Id == magazineId).Select(m => m.Title).FirstOrDefault() }).ToListAsync();
        return Ok(new {
            byMonth = rows.GroupBy(r => r.PaidAt!.Value.ToString("yyyy-MM")).Select(g => new { name = g.Key, total = g.Sum(r => r.Price) }),
            byMagazine = rows.GroupBy(r => r.IsSubscription ? "Subscription" : r.Magazine).Select(g => new { name = g.Key, total = g.Sum(r => r.Price) })
        });
    }
}
