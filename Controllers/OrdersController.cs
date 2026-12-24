using MagazineServer.Data;
using MagazineServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public class OrdersController(AppDbContext db) : ControllerBase
{
    public record Item(int? IssueId, int? MagazineId);
    public record OrderInput(List<Item> Items);

    [HttpPost]
    public async Task<IActionResult> Create(OrderInput input)
    {
        if (input.Items.Count == 0) return BadRequest("Your cart is empty.");
        var order = new Order { UserId = User.Id(), CreatedAt = DateTime.UtcNow };
        var lines = new List<OrderItem>();
        foreach (var item in input.Items.Distinct())
        {
            // Prices always come from the database.
            decimal? price = null;
            if (item.IssueId != null && item.MagazineId == null)
                price = await db.Issues.Where(i => i.Id == item.IssueId).Select(i => (decimal?)i.Price).FirstOrDefaultAsync();
            else if (item.MagazineId != null && item.IssueId == null)
                price = await db.Magazines.Where(m => m.Id == item.MagazineId).Select(m => (decimal?)m.SubscriptionPrice).FirstOrDefaultAsync();
            if (price == null) return BadRequest("An item in your cart is no longer available. Remove it and try again.");
            lines.Add(new OrderItem { IssueId = item.IssueId, MagazineId = item.MagazineId, Price = price.Value });
        }
        order.Total = lines.Sum(l => l.Price);
        db.Orders.Add(order);
        // Save the order and its items in one SaveChanges per step, so ids exist.
        await db.SaveChangesAsync();
        lines.ForEach(l => l.OrderId = order.Id);
        db.OrderItems.AddRange(lines);
        await db.SaveChangesAsync();
        return Ok(new { order.Id, order.Total });
    }

    // Simulated payment: no money or card details are involved.
    [HttpPost("{id:int}/pay")]
    public async Task<IActionResult> Pay(int id)
    {
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id && o.UserId == User.Id());
        if (order == null) return NotFound();
        if (order.Status != "Paid") { order.Status = "Paid"; order.PaidAt = DateTime.UtcNow; await db.SaveChangesAsync(); }
        return NoContent();
    }

    [HttpGet]
    public async Task<IActionResult> History()
    {
        var userId = User.Id();
        return Ok(await db.Orders.Where(o => o.UserId == userId).OrderByDescending(o => o.CreatedAt).ToListAsync());
    }
}
