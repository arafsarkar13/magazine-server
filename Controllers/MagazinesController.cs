using MagazineServer.Data;
using MagazineServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Controllers;

[ApiController]
[Route("api/magazines")]
public class MagazinesController(AppDbContext db, IConfiguration config) : ControllerBase
{
    // Public store info, e.g. the all-access subscription price.
    [HttpGet("info")]
    public IActionResult Info() => Ok(new { subscriptionPrice = config.GetValue<decimal>("SubscriptionPrice") });

    [HttpGet]
    public async Task<IActionResult> List(int? category, string? search)
    {
        var q = db.Magazines.AsQueryable();
        if (category != null) q = q.Where(m => m.CategoryId == category);
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(m => m.Title.Contains(search) || m.Publisher.Contains(search));
        return Ok(await q.OrderBy(m => m.Title).Select(m => new {
            m.Id, m.Title, m.Publisher, m.CategoryId,
            coverIssueId = db.Issues.Where(i => i.MagazineId == m.Id).OrderByDescending(i => i.PublishedOn).Select(i => (int?)i.Id).FirstOrDefault()
        }).ToListAsync());
    }

    // Newest issues across all magazines, for the home page.
    [HttpGet("issues/latest")]
    public async Task<IActionResult> LatestIssues() => Ok(await (from i in db.Issues
        join m in db.Magazines on i.MagazineId equals m.Id
        orderby i.PublishedOn descending
        select new { i.Id, i.Title, i.Price, i.PublishedOn, MagazineId = m.Id, Magazine = m.Title })
        .Take(8).ToListAsync());

    [HttpGet("categories")]
    public async Task<IActionResult> Categories() => Ok(await db.Categories.OrderBy(c => c.Name).ToListAsync());

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var magazine = await db.Magazines.FindAsync(id);
        if (magazine == null) return NotFound();
        var issues = await db.Issues.Where(i => i.MagazineId == id).OrderByDescending(i => i.PublishedOn)
            .Select(i => new { i.Id, i.Title, i.Price, i.PublishedOn, hasSample = i.SamplePdf.Length > 0 }).ToListAsync();
        var reviews = await (from r in db.Reviews join u in db.Users on r.UserId equals u.Id
                             where r.MagazineId == id select new { u.Name, r.Rating, r.Comment }).ToListAsync();
        return Ok(new { magazine, issues, reviews });
    }

    [HttpGet("issues/{id:int}/cover")]
    public async Task<IActionResult> Cover(int id)
    {
        var data = await db.Issues.Where(i => i.Id == id).Select(i => i.Cover).FirstOrDefaultAsync();
        if (data == null || data.Length == 0) return NotFound();
        return File(data, data[0] == 0x89 ? "image/png" : "image/jpeg");
    }

    [HttpGet("issues/{id:int}/sample")]
    public async Task<IActionResult> Sample(int id)
    {
        var data = await db.Issues.Where(i => i.Id == id).Select(i => i.SamplePdf).FirstOrDefaultAsync();
        return data == null || data.Length == 0 ? NotFound() : File(data, "application/pdf");
    }
}
