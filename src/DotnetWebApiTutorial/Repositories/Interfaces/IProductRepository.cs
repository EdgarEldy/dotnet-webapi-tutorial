using DotnetWebApiTutorial.Models;

namespace DotnetWebApiTutorial.Repositories.Interfaces;

public interface IProductRepository
{
    Task<(IReadOnlyList<Product> Items, int TotalCount)> GetAllAsync(int page, int pageSize, long? categoryId);
    Task<Product?> GetByIdAsync(long id);
    Task<bool> ExistsByCategoryIdAsync(long categoryId);
    Task AddAsync(Product product);
    Task UpdateAsync(Product product);
    Task DeleteAsync(Product product);
}
