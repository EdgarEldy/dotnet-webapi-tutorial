namespace DotnetWebApiTutorial.Models;

public class Category
{
    public long Id { get; set; }
    public string CategoryName { get; set; } = string.Empty;

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
