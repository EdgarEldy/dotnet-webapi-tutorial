namespace DotnetWebApiTutorial.Dtos.Product;

public record ProductResponse(long Id, long CategoryId, string ProductName, double UnitPrice);
