namespace MagazineServer.Models;

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int? IssueId { get; set; }
    public int? MagazineId { get; set; }
    public decimal Price { get; set; }
}
