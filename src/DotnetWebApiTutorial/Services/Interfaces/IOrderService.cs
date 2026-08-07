using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Order;

namespace DotnetWebApiTutorial.Services.Interfaces;

public interface IOrderService
{
    Task<PageResponse<OrderResponse>> GetAllAsync(int page, int pageSize, long? customerId, long? productId);
    Task<OrderResponse> GetByIdAsync(long id);
    Task<OrderResponse> CreateAsync(OrderRequest request);
    Task<OrderResponse> UpdateAsync(long id, OrderRequest request);
    Task DeleteAsync(long id);
}
