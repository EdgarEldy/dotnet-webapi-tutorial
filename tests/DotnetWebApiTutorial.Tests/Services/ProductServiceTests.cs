using DotnetWebApiTutorial.Dtos.Product;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Mapping;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Interfaces;
using DotnetWebApiTutorial.Services.Implementations;
using Mapster;
using MapsterMapper;
using Moq;

namespace DotnetWebApiTutorial.Tests.Services;

public class ProductServiceTests
{
    private readonly Mock<IProductRepository> _repositoryMock = new();
    private readonly Mock<ICategoryRepository> _categoryRepositoryMock = new();
    private readonly ProductService _sut;

    public ProductServiceTests()
    {
        var config = new TypeAdapterConfig();
        MapsterConfig.RegisterMappings(config);
        IMapper mapper = new Mapper(config);

        // Default: the referenced category exists, so Create/Update happy-path
        // tests don't need to set this up individually. Tests exercising the
        // "unknown category" rejection path override this per-test.
        _categoryRepositoryMock
            .Setup(r => r.GetByIdAsync(It.IsAny<long>()))
            .ReturnsAsync(new Category { Id = 1, CategoryName = "Books" });

        _sut = new ProductService(_repositoryMock.Object, _categoryRepositoryMock.Object, mapper);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsPaginatedMappedResults()
    {
        var products = new List<Product>
        {
            new() { Id = 1, CategoryId = 1, ProductName = "Widget", UnitPrice = 9.99 },
            new() { Id = 2, CategoryId = 1, ProductName = "Gadget", UnitPrice = 19.99 },
        };
        _repositoryMock
            .Setup(r => r.GetAllAsync(2, 5, null))
            .ReturnsAsync((products, 12));

        var result = await _sut.GetAllAsync(2, 5, null);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(1, result.Items[0].Id);
        Assert.Equal("Widget", result.Items[0].ProductName);
        Assert.Equal(2, result.Items[1].Id);
        Assert.Equal("Gadget", result.Items[1].ProductName);
        Assert.Equal(2, result.Page);
        Assert.Equal(5, result.PageSize);
        Assert.Equal(12, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        _repositoryMock.Verify(r => r.GetAllAsync(2, 5, null), Times.Once);
    }

    [Fact]
    public async Task GetAllAsync_PassesCategoryIdFilterThrough()
    {
        var products = new List<Product>
        {
            new() { Id = 1, CategoryId = 3, ProductName = "Widget", UnitPrice = 9.99 },
        };
        _repositoryMock
            .Setup(r => r.GetAllAsync(1, 10, 3))
            .ReturnsAsync((products, 1));

        var result = await _sut.GetAllAsync(1, 10, 3);

        Assert.Single(result.Items);
        Assert.Equal(3, result.Items[0].CategoryId);
        _repositoryMock.Verify(r => r.GetAllAsync(1, 10, 3), Times.Once);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsMappedResponse_WhenProductExists()
    {
        var product = new Product { Id = 1, CategoryId = 1, ProductName = "Widget", UnitPrice = 9.99 };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(product);

        var result = await _sut.GetByIdAsync(1);

        Assert.Equal(1, result.Id);
        Assert.Equal(1, result.CategoryId);
        Assert.Equal("Widget", result.ProductName);
        Assert.Equal(9.99, result.UnitPrice);
    }

    [Fact]
    public async Task GetByIdAsync_ThrowsResourceNotFoundException_WhenProductDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Product?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.GetByIdAsync(99));
    }

    [Fact]
    public async Task CreateAsync_MapsPersistsAndReturnsMappedResponse()
    {
        var request = new ProductRequest(1, "Widget", 9.99);
        Product? persisted = null;
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Product>()))
            .Callback<Product>(p =>
            {
                p.Id = 7;
                persisted = p;
            })
            .Returns(Task.CompletedTask);

        var result = await _sut.CreateAsync(request);

        Assert.NotNull(persisted);
        Assert.Equal(1, persisted!.CategoryId);
        Assert.Equal("Widget", persisted.ProductName);
        Assert.Equal(9.99, persisted.UnitPrice);
        Assert.Equal(7, result.Id);
        Assert.Equal("Widget", result.ProductName);
        _categoryRepositoryMock.Verify(r => r.GetByIdAsync(1), Times.Once);
        _repositoryMock.Verify(r => r.AddAsync(It.Is<Product>(p => p.ProductName == "Widget")), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_ThrowsResourceNotFoundException_WhenCategoryDoesNotExist()
    {
        _categoryRepositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Category?)null);
        var request = new ProductRequest(99, "Widget", 9.99);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.CreateAsync(request));

        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Product>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_MapsPersistsAndReturnsMappedResponse_WhenProductExists()
    {
        var existing = new Product { Id = 1, CategoryId = 1, ProductName = "Old Name", UnitPrice = 5.00 };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.UpdateAsync(It.IsAny<Product>())).Returns(Task.CompletedTask);

        var result = await _sut.UpdateAsync(1, new ProductRequest(1, "New Name", 12.50));

        Assert.Equal(1, result.Id);
        Assert.Equal("New Name", result.ProductName);
        Assert.Equal(12.50, result.UnitPrice);
        _repositoryMock.Verify(
            r => r.UpdateAsync(It.Is<Product>(p => p.Id == 1 && p.ProductName == "New Name" && p.UnitPrice == 12.50)),
            Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsResourceNotFoundException_WhenProductDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Product?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.UpdateAsync(99, new ProductRequest(1, "New Name", 12.50)));

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsResourceNotFoundException_WhenNewCategoryDoesNotExist()
    {
        var existing = new Product { Id = 1, CategoryId = 1, ProductName = "Old Name", UnitPrice = 5.00 };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _categoryRepositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Category?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.UpdateAsync(1, new ProductRequest(99, "New Name", 12.50)));

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_CallsRepositoryDelete_WhenProductExists()
    {
        var existing = new Product { Id = 1, CategoryId = 1, ProductName = "Widget", UnitPrice = 9.99 };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.DeleteAsync(existing)).Returns(Task.CompletedTask);

        await _sut.DeleteAsync(1);

        _repositoryMock.Verify(r => r.DeleteAsync(existing), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_ThrowsResourceNotFoundException_WhenProductDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Product?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.DeleteAsync(99));

        _repositoryMock.Verify(r => r.DeleteAsync(It.IsAny<Product>()), Times.Never);
    }
}
