namespace DotnetWebApiTutorial.Models;

public class Product
{
    public long Id { get; set; }
    public long CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public string ProductName { get; set; } = string.Empty;
    public double UnitPrice { get; set; }

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
