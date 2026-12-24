namespace MagazineServer.Models;

public class Magazine
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal SubscriptionPrice { get; set; }
    public int CategoryId { get; set; }
}
