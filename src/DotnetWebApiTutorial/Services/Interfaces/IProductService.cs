using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Product;

namespace DotnetWebApiTutorial.Services.Interfaces;

public interface IProductService
{
    Task<PageResponse<ProductResponse>> GetAllAsync(int page, int pageSize, long? categoryId);
    Task<ProductResponse> GetByIdAsync(long id);
    Task<ProductResponse> CreateAsync(ProductRequest request);
    Task<ProductResponse> UpdateAsync(long id, ProductRequest request);
    Task DeleteAsync(long id);
}
