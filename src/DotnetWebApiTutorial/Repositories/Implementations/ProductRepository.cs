using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DotnetWebApiTutorial.Repositories.Implementations;

public class ProductRepository(AppDbContext context) : IProductRepository
{
    public async Task<(IReadOnlyList<Product> Items, int TotalCount)> GetAllAsync(int page, int pageSize, long? categoryId)
    {
        var query = context.Products.AsNoTracking().OrderBy(p => p.Id).AsQueryable();

        if (categoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public Task<Product?> GetByIdAsync(long id) =>
        context.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id);

    public Task<bool> ExistsByCategoryIdAsync(long categoryId) =>
        context.Products.AsNoTracking().AnyAsync(p => p.CategoryId == categoryId);

    public async Task AddAsync(Product product)
    {
        context.Products.Add(product);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Product product)
    {
        context.Products.Update(product);
        await context.SaveChangesAsync();
    }

    public async Task DeleteAsync(Product product)
    {
        context.Products.Remove(product);
        await context.SaveChangesAsync();
    }
}
