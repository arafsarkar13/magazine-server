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
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var userId = User.Id();
        var purchasedIds = await Access.PurchasedIssues(db, userId).Select(s => s.Id).ToListAsync();
        var subscribed = await Access.IsSubscriber(db, userId);
        var issues = subscribed ? db.Issues.AsQueryable() : Access.PurchasedIssues(db, userId);
        return Ok(await (from s in issues join m in db.Magazines on s.MagazineId equals m.Id
            orderby s.PublishedOn descending
            select new { s.Id, s.Title, magazine = m.Title, downloadable = purchasedIds.Contains(s.Id) }).ToListAsync());
    }

    // Lets pages show the right buttons without guessing.
    [HttpGet("access")]
    public async Task<IActionResult> AccessInfo()
    {
        var userId = User.Id();
        return Ok(new {
            subscribedUntil = await Access.SubscriptionUntil(db, userId),
            ownedIssueIds = await Access.PurchasedIssues(db, userId).Select(s => s.Id).ToListAsync()
        });
    }

    [HttpGet("{id:int}/file")]
    public async Task<IActionResult> Read(int id, bool download = false)
    {
        var userId = User.Id();
        var issue = await db.Issues.FindAsync(id);
        if (issue == null || issue.FullPdf.Length == 0) return NotFound("This file is not available.");

        var purchased = await Access.PurchasedIssues(db, userId).AnyAsync(s => s.Id == id);
        // Subscribers read online; downloads are only for issues they bought.
        var allowed = download ? purchased : purchased || await Access.IsSubscriber(db, userId);
        if (!allowed) return NotFound("This file is not available.");
        return download ? File(issue.FullPdf, "application/pdf", $"issue-{id}.pdf") : File(issue.FullPdf, "application/pdf");
    }
}
