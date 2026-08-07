using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DotnetWebApiTutorial.Repositories.Implementations;

public class CustomerRepository(AppDbContext context) : ICustomerRepository
{
    public async Task<(IReadOnlyList<Customer> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search)
    {
        var query = context.Customers.AsNoTracking().OrderBy(c => c.Id).AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            // ToLower/Contains (rather than EF.Functions.ILike) so the query
            // translates the same way across providers — real PostgreSQL in
            // integration tests and the InMemory provider used by
            // WebApplicationFactory-based E2E tests.
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                c.FirstName.ToLower().Contains(term) ||
                c.LastName.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public Task<Customer?> GetByIdAsync(long id) =>
        context.Customers.FirstOrDefaultAsync(c => c.Id == id);

    public Task<Customer?> GetByEmailAsync(string email) =>
        context.Customers.FirstOrDefaultAsync(c => c.Email == email);

    public async Task AddAsync(Customer customer)
    {
        context.Customers.Add(customer);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Customer customer)
    {
        context.Customers.Update(customer);
        await context.SaveChangesAsync();
    }

    public async Task DeleteAsync(Customer customer)
    {
        context.Customers.Remove(customer);
        await context.SaveChangesAsync();
    }
}
