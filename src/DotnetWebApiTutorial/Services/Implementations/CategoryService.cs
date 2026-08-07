using DotnetWebApiTutorial.Dtos.Category;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Repositories.Interfaces;
using DotnetWebApiTutorial.Services.Interfaces;
using MapsterMapper;
using CategoryModel = DotnetWebApiTutorial.Models.Category;

namespace DotnetWebApiTutorial.Services.Implementations;

public class CategoryService(ICategoryRepository repository, IMapper mapper) : ICategoryService
{
    public async Task<PageResponse<CategoryResponse>> GetAllAsync(int page, int pageSize)
    {
        var (items, totalCount) = await repository.GetAllAsync(page, pageSize);

        return new PageResponse<CategoryResponse>(
            mapper.Map<List<CategoryResponse>>(items),
            page,
            pageSize,
            totalCount);
    }

    public async Task<CategoryResponse> GetByIdAsync(long id)
    {
        var category = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Category with id {id} was not found.");

        return mapper.Map<CategoryResponse>(category);
    }

    public async Task<CategoryResponse> CreateAsync(CategoryRequest request)
    {
        var category = mapper.Map<CategoryModel>(request);

        await repository.AddAsync(category);

        return mapper.Map<CategoryResponse>(category);
    }

    public async Task<CategoryResponse> UpdateAsync(long id, CategoryRequest request)
    {
        var category = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Category with id {id} was not found.");

        category.CategoryName = request.CategoryName;

        await repository.UpdateAsync(category);

        return mapper.Map<CategoryResponse>(category);
    }

    public async Task DeleteAsync(long id)
    {
        var category = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Category with id {id} was not found.");

        await repository.DeleteAsync(category);
    }
}
