using MagazineServer.Data;
using MagazineServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Controllers;

[ApiController]
[Route("api/library")]
[Authorize]
public class LibraryController(AppDbContext db) : ControllerBase
{
    IQueryable<Issue> Owned()
    {
        var userId = User.Id();
        var since = DateTime.UtcNow.AddYears(-1);
        var paid = from i in db.OrderItems join o in db.Orders on i.OrderId equals o.Id
                   where o.UserId == userId && o.Status == "Paid"
                   select new { i.IssueId, i.MagazineId, o.PaidAt };
        return db.Issues.Where(s => paid.Any(p => p.IssueId == s.Id ||
            (p.MagazineId == s.MagazineId && p.PaidAt > since && s.PublishedOn <= p.PaidAt!.Value.AddYears(1))));
    }

    [HttpGet]
    public async Task<IActionResult> List() => Ok(await (from s in Owned() join m in db.Magazines on s.MagazineId equals m.Id
        orderby s.PublishedOn descending select new { s.Id, s.Title, magazine = m.Title }).ToListAsync());

    [HttpGet("{id:int}/file")]
    public async Task<IActionResult> Read(int id, bool download = false)
    {
        var data = await Owned().Where(s => s.Id == id).Select(s => s.FullPdf).FirstOrDefaultAsync();
        if (data == null || data.Length == 0) return NotFound("This file is not available.");
        return download ? File(data, "application/pdf", $"issue-{id}.pdf") : File(data, "application/pdf");
    }
}
