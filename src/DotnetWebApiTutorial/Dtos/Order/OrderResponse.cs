namespace DotnetWebApiTutorial.Dtos.Order;

public record OrderResponse(long Id, long CustomerId, long ProductId, int Quantity, double Total);
