using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Order;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Repositories.Interfaces;
using DotnetWebApiTutorial.Services.Interfaces;
using MapsterMapper;
using OrderModel = DotnetWebApiTutorial.Models.Order;

namespace DotnetWebApiTutorial.Services.Implementations;

public class OrderService(
    IOrderRepository repository,
    ICustomerRepository customerRepository,
    IProductRepository productRepository,
    IMapper mapper) : IOrderService
{
    public async Task<PageResponse<OrderResponse>> GetAllAsync(int page, int pageSize, long? customerId, long? productId)
    {
        var (items, totalCount) = await repository.GetAllAsync(page, pageSize, customerId, productId);

        return new PageResponse<OrderResponse>(
            mapper.Map<List<OrderResponse>>(items),
            page,
            pageSize,
            totalCount);
    }

    public async Task<OrderResponse> GetByIdAsync(long id)
    {
        var order = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Order with id {id} was not found.");

        return mapper.Map<OrderResponse>(order);
    }

    public async Task<OrderResponse> CreateAsync(OrderRequest request)
    {
        await EnsureCustomerExistsAsync(request.CustomerId);
        var product = await GetProductOrThrowAsync(request.ProductId);

        var order = mapper.Map<OrderModel>(request);
        order.Total = order.Quantity * product.UnitPrice;

        await repository.AddAsync(order);

        return mapper.Map<OrderResponse>(order);
    }

    public async Task<OrderResponse> UpdateAsync(long id, OrderRequest request)
    {
        var order = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Order with id {id} was not found.");

        await EnsureCustomerExistsAsync(request.CustomerId);
        var product = await GetProductOrThrowAsync(request.ProductId);

        order.CustomerId = request.CustomerId;
        order.ProductId = request.ProductId;
        order.Quantity = request.Quantity;
        // Total is always server-computed from the current Quantity and the
        // current Product's UnitPrice, so it stays correct whether Quantity,
        // ProductId, or both changed on this update.
        order.Total = order.Quantity * product.UnitPrice;

        await repository.UpdateAsync(order);

        return mapper.Map<OrderResponse>(order);
    }

    public async Task DeleteAsync(long id)
    {
        var order = await repository.GetByIdAsync(id)
            ?? throw new ResourceNotFoundException($"Order with id {id} was not found.");

        await repository.DeleteAsync(order);
    }

    private async Task EnsureCustomerExistsAsync(long customerId)
    {
        _ = await customerRepository.GetByIdAsync(customerId)
            ?? throw new ResourceNotFoundException($"Customer with id {customerId} was not found.");
    }

    private async Task<Models.Product> GetProductOrThrowAsync(long productId) =>
        await productRepository.GetByIdAsync(productId)
            ?? throw new ResourceNotFoundException($"Product with id {productId} was not found.");
}
