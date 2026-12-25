using System.Text.Json;
using System.Text.RegularExpressions;
using MagazineServer.Data;
using MagazineServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public class OrdersController(AppDbContext db, IConfiguration config, IHttpClientFactory http) : ControllerBase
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

    // Starts a real payment: posts the order to SSLCommerz and returns the gateway URL.
    [HttpPost("{id:int}/pay")]
    public async Task<IActionResult> Pay(int id)
    {
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id && o.UserId == User.Id());
        if (order == null) return NotFound();
        if (order.Status == "Paid") return BadRequest("This order is already paid.");

        var storeId = config["SslCommerz:StoreId"];
        var storePass = config["SslCommerz:StorePassword"];
        var siteUrl = config["SiteUrl"]?.TrimEnd('/');
        if (string.IsNullOrEmpty(storeId) || string.IsNullOrEmpty(storePass) || string.IsNullOrEmpty(siteUrl))
            return BadRequest("Online payment is not configured yet.");

        var user = await db.Users.FindAsync(order.UserId);
        // A new id per attempt: SSLCommerz rejects a reused tran_id.
        order.TransactionId = $"T{order.Id}-{Guid.NewGuid():N}"[..24];
        await db.SaveChangesAsync();

        var fields = new Dictionary<string, string>
        {
            ["store_id"] = storeId,
            ["store_passwd"] = storePass,
            ["total_amount"] = order.Total.ToString("0.00"),
            ["currency"] = "BDT",
            ["tran_id"] = order.TransactionId,
            ["success_url"] = $"{siteUrl}/api/payments/success",
            ["fail_url"] = $"{siteUrl}/api/payments/fail",
            ["cancel_url"] = $"{siteUrl}/api/payments/cancel",
            ["ipn_url"] = $"{siteUrl}/api/payments/ipn",
            ["shipping_method"] = "NO",
            ["product_name"] = $"Order #{order.Id} - Digital Magazine Store",
            ["product_category"] = "Magazines",
            ["product_profile"] = "non-physical-goods",
            ["cus_name"] = user?.Name ?? "",
            ["cus_email"] = user?.Email ?? "",
            ["cus_country"] = "Bangladesh",
            ["cus_city"] = "Dhaka",
            ["cus_state"] = "Dhaka",
            ["cus_postcode"] = "1205",
            ["cus_add1"] = "Dhaka",
            ["cus_add2"] = "Bangladesh",
            ["cus_phone"] = "01700000000"
        };

        var client = http.CreateClient();
        var res = await client.PostAsync("https://sandbox.sslcommerz.com/gwprocess/v4/api.php", new FormUrlEncodedContent(fields));
        var html = await res.Content.ReadAsStringAsync();
        // The gateway answers JSON: {"status":"SUCCESS","GatewayPageURL":"..."} or {"status":"FAILED","failedreason":"..."}
        try
        {
            using var doc = JsonDocument.Parse(html);
            var root = doc.RootElement;
            if (root.TryGetProperty("GatewayPageURL", out var page) && page.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(page.GetString()))
                return Ok(new { url = page.GetString() });
            if (root.TryGetProperty("failedreason", out var reason) && !string.IsNullOrWhiteSpace(reason.GetString()))
                return BadRequest("Payment gateway error: " + reason.GetString());
        }
        catch (JsonException) { }
        var match = Regex.Match(html, "action=\"([^\"]+)\"");
        if (match.Success) return Ok(new { url = match.Groups[1].Value });
        return BadRequest("The payment gateway did not respond. Please try again.");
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
