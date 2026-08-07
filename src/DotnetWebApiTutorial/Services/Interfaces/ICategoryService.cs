using DotnetWebApiTutorial.Dtos.Category;
using DotnetWebApiTutorial.Dtos.Common;

namespace DotnetWebApiTutorial.Services.Interfaces;

public interface ICategoryService
{
    Task<PageResponse<CategoryResponse>> GetAllAsync(int page, int pageSize);
    Task<CategoryResponse> GetByIdAsync(long id);
    Task<CategoryResponse> CreateAsync(CategoryRequest request);
    Task<CategoryResponse> UpdateAsync(long id, CategoryRequest request);
    Task DeleteAsync(long id);
}
