namespace DotnetWebApiTutorial.Dtos.Product;

public record ProductRequest(long CategoryId, string ProductName, double UnitPrice);
