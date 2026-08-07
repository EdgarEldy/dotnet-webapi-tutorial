namespace DotnetWebApiTutorial.Dtos.Order;

public record OrderRequest(long CustomerId, long ProductId, int Quantity);
