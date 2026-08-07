using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Customer;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Repositories.Interfaces;
using DotnetWebApiTutorial.Services.Interfaces;
using MapsterMapper;
using CustomerModel = DotnetWebApiTutorial.Models.Customer;

namespace DotnetWebApiTutorial.Services.Implementations;

public class CustomerService(
    ICustomerRepository repository,
    IMapper mapper) : ICustomerService
{
    public async Task<PageResponse<CustomerResponse>> GetAllAsync(int page, int pageSize, string? search)
    {
        var (items, totalCount) = await repository.GetAllAsync(page, pageSize, search);

        return new PageResponse<CustomerResponse>(
            mapper.Map<List<CustomerResponse>>(items),
            page,
            pageSize,
            totalCount);
    }

    public async Task<CustomerResponse> GetByIdAsync(long id)
    {
        var customer = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Customer with id {id} was not found.");

        return mapper.Map<CustomerResponse>(customer);
    }

    public async Task<CustomerResponse> CreateAsync(CustomerRequest request)
    {
        await EnsureEmailIsAvailableAsync(request.Email, excludeCustomerId: null);

        var customer = mapper.Map<CustomerModel>(request);

        await repository.AddAsync(customer);

        return mapper.Map<CustomerResponse>(customer);
    }

    public async Task<CustomerResponse> UpdateAsync(long id, CustomerRequest request)
    {
        var customer = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Customer with id {id} was not found.");

        await EnsureEmailIsAvailableAsync(request.Email, excludeCustomerId: id);

        customer.FirstName = request.FirstName;
        customer.LastName = request.LastName;
        customer.Telephone = request.Telephone;
        customer.Email = request.Email;
        customer.Address = request.Address;

        await repository.UpdateAsync(customer);

        return mapper.Map<CustomerResponse>(customer);
    }

    public async Task DeleteAsync(long id)
    {
        var customer = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Customer with id {id} was not found.");

        await repository.DeleteAsync(customer);
    }

    private async Task EnsureEmailIsAvailableAsync(string email, long? excludeCustomerId)
    {
        var existing = await repository.GetByEmailAsync(email);

        if (existing is not null && existing.Id != excludeCustomerId)
        {
            throw new BusinessRuleException($"Email '{email}' is already in use by another customer.");
        }
    }
}
