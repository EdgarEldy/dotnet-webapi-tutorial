using DotnetWebApiTutorial.Dtos.Order;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Mapping;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Interfaces;
using DotnetWebApiTutorial.Services.Implementations;
using Mapster;
using MapsterMapper;
using Moq;

namespace DotnetWebApiTutorial.Tests.Services;

public class OrderServiceTests
{
    private readonly Mock<IOrderRepository> _repositoryMock = new();
    private readonly Mock<ICustomerRepository> _customerRepositoryMock = new();
    private readonly Mock<IProductRepository> _productRepositoryMock = new();
    private readonly OrderService _sut;

    public OrderServiceTests()
    {
        var config = new TypeAdapterConfig();
        MapsterConfig.RegisterMappings(config);
        IMapper mapper = new Mapper(config);

        // Default: the referenced customer and product both exist, so
        // Create/Update happy-path tests don't need to set this up
        // individually. Tests exercising the "unknown customer/product"
        // rejection paths override this per-test.
        _customerRepositoryMock
            .Setup(r => r.GetByIdAsync(It.IsAny<long>()))
            .ReturnsAsync(new Customer { Id = 1, FirstName = "Ada", LastName = "Lovelace", Telephone = "555-0001", Email = "ada@example.com", Address = "1 Analytical Engine Way" });

        _productRepositoryMock
            .Setup(r => r.GetByIdAsync(It.IsAny<long>()))
            .ReturnsAsync(new Product { Id = 1, CategoryId = 1, ProductName = "Widget", UnitPrice = 9.99 });

        _sut = new OrderService(_repositoryMock.Object, _customerRepositoryMock.Object, _productRepositoryMock.Object, mapper);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsPaginatedMappedResults()
    {
        var orders = new List<Order>
        {
            new() { Id = 1, CustomerId = 1, ProductId = 1, Quantity = 2, Total = 19.98 },
            new() { Id = 2, CustomerId = 1, ProductId = 2, Quantity = 1, Total = 5.00 },
        };
        _repositoryMock
            .Setup(r => r.GetAllAsync(2, 5, null, null))
            .ReturnsAsync((orders, 12));

        var result = await _sut.GetAllAsync(2, 5, null, null);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(1, result.Items[0].Id);
        Assert.Equal(2, result.Items[1].Id);
        Assert.Equal(2, result.Page);
        Assert.Equal(5, result.PageSize);
        Assert.Equal(12, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        _repositoryMock.Verify(r => r.GetAllAsync(2, 5, null, null), Times.Once);
    }

    [Fact]
    public async Task GetAllAsync_PassesCustomerIdAndProductIdFiltersThrough()
    {
        var orders = new List<Order>
        {
            new() { Id = 1, CustomerId = 3, ProductId = 7, Quantity = 2, Total = 19.98 },
        };
        _repositoryMock
            .Setup(r => r.GetAllAsync(1, 10, 3, 7))
            .ReturnsAsync((orders, 1));

        var result = await _sut.GetAllAsync(1, 10, 3, 7);

        Assert.Single(result.Items);
        Assert.Equal(3, result.Items[0].CustomerId);
        Assert.Equal(7, result.Items[0].ProductId);
        _repositoryMock.Verify(r => r.GetAllAsync(1, 10, 3, 7), Times.Once);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsMappedResponse_WhenOrderExists()
    {
        var order = new Order { Id = 1, CustomerId = 1, ProductId = 1, Quantity = 2, Total = 19.98 };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(order);

        var result = await _sut.GetByIdAsync(1);

        Assert.Equal(1, result.Id);
        Assert.Equal(1, result.CustomerId);
        Assert.Equal(1, result.ProductId);
        Assert.Equal(2, result.Quantity);
        Assert.Equal(19.98, result.Total);
    }

    [Fact]
    public async Task GetByIdAsync_ThrowsResourceNotFoundException_WhenOrderDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Order?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.GetByIdAsync(99));
    }

    [Fact]
    public async Task CreateAsync_ComputesTotalAsQuantityTimesUnitPrice()
    {
        _productRepositoryMock
            .Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new Product { Id = 1, CategoryId = 1, ProductName = "Widget", UnitPrice = 9.99 });
        var request = new OrderRequest(1, 1, 3);
        Order? persisted = null;
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Order>()))
            .Callback<Order>(o =>
            {
                o.Id = 7;
                persisted = o;
            })
            .Returns(Task.CompletedTask);

        var result = await _sut.CreateAsync(request);

        Assert.NotNull(persisted);
        Assert.Equal(3 * 9.99, persisted!.Total);
        Assert.Equal(3 * 9.99, result.Total);
        Assert.Equal(7, result.Id);
        Assert.Equal(3, result.Quantity);
        _repositoryMock.Verify(r => r.AddAsync(It.Is<Order>(o => o.Total == 3 * 9.99)), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_ThrowsResourceNotFoundException_WhenCustomerDoesNotExist()
    {
        _customerRepositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Customer?)null);
        var request = new OrderRequest(99, 1, 2);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.CreateAsync(request));

        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Order>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ThrowsResourceNotFoundException_WhenProductDoesNotExist()
    {
        _productRepositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Product?)null);
        var request = new OrderRequest(1, 99, 2);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.CreateAsync(request));

        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Order>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_RecomputesTotal_WhenQuantityChanges()
    {
        var existing = new Order { Id = 1, CustomerId = 1, ProductId = 1, Quantity = 2, Total = 19.98 };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _productRepositoryMock
            .Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new Product { Id = 1, CategoryId = 1, ProductName = "Widget", UnitPrice = 9.99 });
        _repositoryMock.Setup(r => r.UpdateAsync(It.IsAny<Order>())).Returns(Task.CompletedTask);

        var result = await _sut.UpdateAsync(1, new OrderRequest(1, 1, 5));

        Assert.Equal(5, result.Quantity);
        Assert.Equal(5 * 9.99, result.Total);
        _repositoryMock.Verify(
            r => r.UpdateAsync(It.Is<Order>(o => o.Id == 1 && o.Quantity == 5 && o.Total == 5 * 9.99)),
            Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_RecomputesTotal_WhenProductChangesToDifferentUnitPrice()
    {
        // Quantity is unchanged (still 2), but ProductId now points to a
        // product with a different UnitPrice. Because OrderService always
        // recomputes Total from the current Quantity and the current
        // Product's UnitPrice (rather than only recomputing when Quantity
        // itself changes), this must reflect the new product's price.
        var existing = new Order { Id = 1, CustomerId = 1, ProductId = 1, Quantity = 2, Total = 19.98 };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _productRepositoryMock
            .Setup(r => r.GetByIdAsync(2))
            .ReturnsAsync(new Product { Id = 2, CategoryId = 1, ProductName = "Gadget", UnitPrice = 25.00 });
        _repositoryMock.Setup(r => r.UpdateAsync(It.IsAny<Order>())).Returns(Task.CompletedTask);

        var result = await _sut.UpdateAsync(1, new OrderRequest(1, 2, 2));

        Assert.Equal(2, result.ProductId);
        Assert.Equal(2, result.Quantity);
        Assert.Equal(2 * 25.00, result.Total);
        _repositoryMock.Verify(
            r => r.UpdateAsync(It.Is<Order>(o => o.Id == 1 && o.ProductId == 2 && o.Total == 2 * 25.00)),
            Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsResourceNotFoundException_WhenOrderDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Order?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.UpdateAsync(99, new OrderRequest(1, 1, 2)));

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Order>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsResourceNotFoundException_WhenNewCustomerDoesNotExist()
    {
        var existing = new Order { Id = 1, CustomerId = 1, ProductId = 1, Quantity = 2, Total = 19.98 };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _customerRepositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Customer?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.UpdateAsync(1, new OrderRequest(99, 1, 2)));

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Order>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsResourceNotFoundException_WhenNewProductDoesNotExist()
    {
        var existing = new Order { Id = 1, CustomerId = 1, ProductId = 1, Quantity = 2, Total = 19.98 };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _productRepositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Product?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.UpdateAsync(1, new OrderRequest(1, 99, 2)));

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Order>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_CallsRepositoryDelete_WhenOrderExists()
    {
        var existing = new Order { Id = 1, CustomerId = 1, ProductId = 1, Quantity = 2, Total = 19.98 };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.DeleteAsync(existing)).Returns(Task.CompletedTask);

        await _sut.DeleteAsync(1);

        _repositoryMock.Verify(r => r.DeleteAsync(existing), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_ThrowsResourceNotFoundException_WhenOrderDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Order?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.DeleteAsync(99));

        _repositoryMock.Verify(r => r.DeleteAsync(It.IsAny<Order>()), Times.Never);
    }
}
