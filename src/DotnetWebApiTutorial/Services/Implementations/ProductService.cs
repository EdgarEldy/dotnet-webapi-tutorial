using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Product;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Repositories.Interfaces;
using DotnetWebApiTutorial.Services.Interfaces;
using MapsterMapper;
using ProductModel = DotnetWebApiTutorial.Models.Product;

namespace DotnetWebApiTutorial.Services.Implementations;

public class ProductService(
    IProductRepository repository,
    ICategoryRepository categoryRepository,
    IMapper mapper) : IProductService
{
    public async Task<PageResponse<ProductResponse>> GetAllAsync(int page, int pageSize, long? categoryId)
    {
        var (items, totalCount) = await repository.GetAllAsync(page, pageSize, categoryId);

        return new PageResponse<ProductResponse>(
            mapper.Map<List<ProductResponse>>(items),
            page,
            pageSize,
            totalCount);
    }

    public async Task<ProductResponse> GetByIdAsync(long id)
    {
        var product = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Product with id {id} was not found.");

        return mapper.Map<ProductResponse>(product);
    }

    public async Task<ProductResponse> CreateAsync(ProductRequest request)
    {
        await EnsureCategoryExistsAsync(request.CategoryId);

        var product = mapper.Map<ProductModel>(request);

        await repository.AddAsync(product);

        return mapper.Map<ProductResponse>(product);
    }

    public async Task<ProductResponse> UpdateAsync(long id, ProductRequest request)
    {
        var product = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Product with id {id} was not found.");

        await EnsureCategoryExistsAsync(request.CategoryId);

        product.CategoryId = request.CategoryId;
        product.ProductName = request.ProductName;
        product.UnitPrice = request.UnitPrice;

        await repository.UpdateAsync(product);

        return mapper.Map<ProductResponse>(product);
    }

    public async Task DeleteAsync(long id)
    {
        var product = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Product with id {id} was not found.");

        await repository.DeleteAsync(product);
    }

    private async Task EnsureCategoryExistsAsync(long categoryId)
    {
        _ = await categoryRepository.GetByIdAsync(categoryId)
            ?? throw new ResourceNotFoundException($"Category with id {categoryId} was not found.");
    }
}
