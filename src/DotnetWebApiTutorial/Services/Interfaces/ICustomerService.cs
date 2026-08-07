using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Customer;

namespace DotnetWebApiTutorial.Services.Interfaces;

public interface ICustomerService
{
    Task<PageResponse<CustomerResponse>> GetAllAsync(int page, int pageSize, string? search);
    Task<CustomerResponse> GetByIdAsync(long id);
    Task<CustomerResponse> CreateAsync(CustomerRequest request);
    Task<CustomerResponse> UpdateAsync(long id, CustomerRequest request);
    Task DeleteAsync(long id);
}
