namespace MagazineServer.Models;

public class Issue
{
    public int Id { get; set; }
    public int MagazineId { get; set; }
    public string Title { get; set; } = "";
    public decimal Price { get; set; }
    public DateTime PublishedOn { get; set; }
    public byte[] Cover { get; set; } = [];
    public byte[] SamplePdf { get; set; } = [];
    public byte[] FullPdf { get; set; } = [];
}
