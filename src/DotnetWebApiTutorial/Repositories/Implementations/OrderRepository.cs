using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DotnetWebApiTutorial.Repositories.Implementations;

public class OrderRepository(AppDbContext context) : IOrderRepository
{
    public async Task<(IReadOnlyList<Order> Items, int TotalCount)> GetAllAsync(int page, int pageSize, long? customerId, long? productId)
    {
        var query = context.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Product)
            .OrderBy(o => o.Id)
            .AsQueryable();

        if (customerId.HasValue)
        {
            query = query.Where(o => o.CustomerId == customerId.Value);
        }

        if (productId.HasValue)
        {
            query = query.Where(o => o.ProductId == productId.Value);
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public Task<Order?> GetByIdAsync(long id) =>
        context.Orders
            .Include(o => o.Customer)
            .Include(o => o.Product)
            .FirstOrDefaultAsync(o => o.Id == id);

    public async Task AddAsync(Order order)
    {
        context.Orders.Add(order);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Order order)
    {
        context.Orders.Update(order);
        await context.SaveChangesAsync();
    }

    public async Task DeleteAsync(Order order)
    {
        context.Orders.Remove(order);
        await context.SaveChangesAsync();
    }
}
