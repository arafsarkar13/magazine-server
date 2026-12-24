using System.Text.Json;
using MagazineServer.Data;
using MagazineServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Controllers;

// SSLCommerz posts here after a payment. These calls come from the
// gateway, not from a logged-in user, so no login is required.
[ApiController]
[Route("api/payments")]
[AllowAnonymous]
public class PaymentsController(AppDbContext db, IConfiguration config, IHttpClientFactory http) : ControllerBase
{
    string Site => (config["SiteUrl"] ?? "").TrimEnd('/');

    [HttpPost("success")]
    public async Task<IActionResult> Success([FromForm] IFormCollection form)
    {
        var (order, paid) = await ValidateAndMarkPaid(form);
        return Redirect303($"{Site}/payment-result.html?status={(paid ? "success" : "failed")}" + (order == null ? "" : $"&order={order.Id}"));
    }

    [HttpPost("fail")]
    public IActionResult Fail([FromForm] IFormCollection form) =>
        Redirect303($"{Site}/payment-result.html?status=failed" + OrderParam(form));

    [HttpPost("cancel")]
    public IActionResult Cancel([FromForm] IFormCollection form) =>
        Redirect303($"{Site}/payment-result.html?status=cancelled" + OrderParam(form));

    [HttpPost("ipn")]
    public async Task<IActionResult> Ipn([FromForm] IFormCollection form)
    {
        var (_, paid) = await ValidateAndMarkPaid(form);
        return Ok(paid ? "IPN accepted" : "IPN rejected");
    }

    string OrderParam(IFormCollection form)
    {
        var tranId = form["tran_id"].ToString();
        var order = db.Orders.FirstOrDefault(o => o.TransactionId == tranId);
        return order == null ? "" : $"&order={order.Id}";
    }

    IActionResult Redirect303(string url)
    {
        Response.Headers.Location = url;
        return StatusCode(StatusCodes.Status303SeeOther);
    }

    // Checks the payment with SSLCommerz, then marks the order paid.
    // Running the same callback twice changes nothing.
    async Task<(Order? Order, bool Paid)> ValidateAndMarkPaid(IFormCollection form)
    {
        var valId = form["val_id"].ToString();
        var tranId = form["tran_id"].ToString();
        if (string.IsNullOrEmpty(valId) || string.IsNullOrEmpty(tranId)) return (null, false);

        var order = await db.Orders.FirstOrDefaultAsync(o => o.TransactionId == tranId);
        if (order == null) return (null, false);
        if (order.Status == "Paid") return (order, true); // already processed

        var storeId = config["SslCommerz:StoreId"];
        var storePass = config["SslCommerz:StorePassword"];
        if (string.IsNullOrEmpty(storeId) || string.IsNullOrEmpty(storePass)) return (order, false);

        var url = "https://sandbox.sslcommerz.com/validator/api/validationserverAPI.php" +
            $"?val_id={Uri.EscapeDataString(valId)}&store_id={Uri.EscapeDataString(storeId)}" +
            $"&store_passwd={Uri.EscapeDataString(storePass)}&v=1&format=json";
        string json;
        try { json = await http.CreateClient().GetStringAsync(url); }
        catch { return (order, false); }

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var status = root.TryGetProperty("status", out var s) ? s.ToString() : "";
        var vTran = root.TryGetProperty("tran_id", out var t) ? t.ToString() : "";
        var amount = root.TryGetProperty("amount", out var a) ? a.ToString() : "";
        var currency = root.TryGetProperty("currency", out var c) ? c.ToString() : "";

        var valid = (status == "VALID" || status == "VALIDATED")
            && vTran == tranId
            && currency == "BDT"
            && decimal.TryParse(amount, out var amt) && amt == order.Total;
        if (!valid) return (order, false);

        order.Status = "Paid";
        order.PaidAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return (order, true);
    }
}
