using DotnetWebApiTutorial.Models;

namespace DotnetWebApiTutorial.Repositories.Interfaces;

public interface ICategoryRepository
{
    Task<(IReadOnlyList<Category> Items, int TotalCount)> GetAllAsync(int page, int pageSize);
    Task<Category?> GetByIdAsync(long id);
    Task AddAsync(Category category);
    Task UpdateAsync(Category category);
    Task DeleteAsync(Category category);
}
