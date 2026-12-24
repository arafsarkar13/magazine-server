using MagazineServer.Data;
using MagazineServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public class OrdersController(AppDbContext db, IConfiguration config) : ControllerBase
{
    public record Item(int IssueId);
    public record OrderInput(List<Item>? Items, bool Subscribe);

    decimal SubscriptionPrice => config.GetValue<decimal>("SubscriptionPrice");

    [HttpPost]
    public async Task<IActionResult> Create(OrderInput input)
    {
        var userId = User.Id();
        var issueIds = (input.Items ?? []).Select(i => i.IssueId).Distinct().ToList();
        if (!input.Subscribe && issueIds.Count == 0) return BadRequest("Your cart is empty.");
        if (input.Subscribe && SubscriptionPrice <= 0) return BadRequest("Subscriptions are not available yet.");
        if (input.Subscribe && await Access.IsSubscriber(db, userId))
            return BadRequest("You already have an active subscription.");

        var order = new Order { UserId = userId, CreatedAt = DateTime.UtcNow };
        var lines = new List<OrderItem>();

        if (input.Subscribe)
            lines.Add(new OrderItem { IsSubscription = true, Price = SubscriptionPrice });

        if (issueIds.Count > 0)
        {
            var issues = await db.Issues.Where(i => issueIds.Contains(i.Id)).ToListAsync();
            if (issues.Count != issueIds.Count) return BadRequest("An item in your cart is no longer available. Remove it and try again.");

            var owned = await Access.PurchasedIssues(db, userId).Select(s => s.Id).ToListAsync();
            if (issues.Any(i => owned.Contains(i.Id)))
                return BadRequest("You already own one or more of these issues.");

            lines.AddRange(issues.Select(i => new OrderItem { IssueId = i.Id, Price = i.Price }));
        }

        order.Total = lines.Sum(l => l.Price);
        db.Orders.Add(order);
        // Save the order first so its id exists for the items.
        await db.SaveChangesAsync();
        lines.ForEach(l => l.OrderId = order.Id);
        db.OrderItems.AddRange(lines);
        await db.SaveChangesAsync();
        return Ok(new { order.Id, order.Total });
    }

    // Starts a real payment: returns the SSLCommerz gateway page URL.
    [HttpPost("{id:int}/pay")]
    public async Task<IActionResult> Pay(int id)
    {
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id && o.UserId == User.Id());
        if (order == null) return NotFound();
        if (order.Status == "Paid") return BadRequest("This order is already paid.");
        // Task C fills this in with the SSLCommerz gateway.
        return BadRequest("Online payment is not set up yet.");
    }

    [HttpGet]
    public async Task<IActionResult> History()
    {
        var userId = User.Id();
        var orders = await db.Orders.Where(o => o.UserId == userId).OrderByDescending(o => o.CreatedAt).ToListAsync();
        var items = await db.OrderItems.Where(i => orders.Select(o => o.Id).Contains(i.OrderId)).ToListAsync();
        return Ok(orders.Select(o => new {
            o.Id, o.CreatedAt, o.PaidAt, o.Total, o.Status,
            items = items.Where(i => i.OrderId == o.Id).Select(i => new { i.IssueId, i.IsSubscription, i.Price })
        }));
    }
}
