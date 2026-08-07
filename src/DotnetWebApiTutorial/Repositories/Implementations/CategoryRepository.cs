using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DotnetWebApiTutorial.Repositories.Implementations;

public class CategoryRepository(AppDbContext context) : ICategoryRepository
{
    public async Task<(IReadOnlyList<Category> Items, int TotalCount)> GetAllAsync(int page, int pageSize)
    {
        var query = context.Categories.AsNoTracking().OrderBy(c => c.Id);

        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public Task<Category?> GetByIdAsync(long id) =>
        context.Categories.FirstOrDefaultAsync(c => c.Id == id);

    public async Task AddAsync(Category category)
    {
        context.Categories.Add(category);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Category category)
    {
        context.Categories.Update(category);
        await context.SaveChangesAsync();
    }

    public async Task DeleteAsync(Category category)
    {
        context.Categories.Remove(category);
        await context.SaveChangesAsync();
    }
}
