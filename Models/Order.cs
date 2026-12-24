namespace MagazineServer.Models;

public class Order
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; } = "Pending";
    public string? TransactionId { get; set; }
}
