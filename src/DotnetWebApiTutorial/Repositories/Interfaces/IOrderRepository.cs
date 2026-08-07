using DotnetWebApiTutorial.Models;

namespace DotnetWebApiTutorial.Repositories.Interfaces;

public interface IOrderRepository
{
    Task<(IReadOnlyList<Order> Items, int TotalCount)> GetAllAsync(int page, int pageSize, long? customerId, long? productId);
    Task<Order?> GetByIdAsync(long id);
    Task AddAsync(Order order);
    Task UpdateAsync(Order order);
    Task DeleteAsync(Order order);
}
