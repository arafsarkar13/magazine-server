using MagazineServer.Data;
using MagazineServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Controllers;

[ApiController]
[Route("api/reviews")]
[Authorize]
public class ReviewsController(AppDbContext db) : ControllerBase
{
    public record ReviewInput(int MagazineId, int Rating, string? Comment);

    [HttpPost]
    public async Task<IActionResult> Save(ReviewInput input)
    {
        if (input.Rating < 1 || input.Rating > 5) return BadRequest("Rating must be 1 to 5.");
        if (!await db.Magazines.AnyAsync(m => m.Id == input.MagazineId)) return NotFound();
        var userId = User.Id();
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.UserId == userId && r.MagazineId == input.MagazineId);
        if (review == null) db.Reviews.Add(review = new Review { UserId = userId, MagazineId = input.MagazineId });
        review.Rating = input.Rating;
        review.Comment = input.Comment ?? "";
        await db.SaveChangesAsync();
        return NoContent();
    }
}
