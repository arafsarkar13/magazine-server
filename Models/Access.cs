using MagazineServer.Data;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Models;

// Rules for who may read or download issues.
public static class Access
{
    // A subscription lasts one year from the payment date.
    public static async Task<DateTime?> SubscriptionUntil(AppDbContext db, int userId)
    {
        var paidAt = await (from i in db.OrderItems
                            join o in db.Orders on i.OrderId equals o.Id
                            where o.UserId == userId && o.Status == "Paid" && i.IsSubscription
                            orderby o.PaidAt descending
                            select o.PaidAt).FirstOrDefaultAsync();
        if (paidAt == null) return null;
        var until = paidAt.Value.AddYears(1);
        return until > DateTime.UtcNow ? until : null;
    }

    public static async Task<bool> IsSubscriber(AppDbContext db, int userId) =>
        await SubscriptionUntil(db, userId) != null;

    // Issues the user bought one by one. These stay readable forever.
    public static IQueryable<Issue> PurchasedIssues(AppDbContext db, int userId)
    {
        var ids = from i in db.OrderItems
                  join o in db.Orders on i.OrderId equals o.Id
                  where o.UserId == userId && o.Status == "Paid" && i.IssueId != null
                  select i.IssueId!.Value;
        return db.Issues.Where(s => ids.Contains(s.Id));
    }
}
