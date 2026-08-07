using DotnetWebApiTutorial.Dtos.Category;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Mapping;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Interfaces;
using DotnetWebApiTutorial.Services.Implementations;
using Mapster;
using MapsterMapper;
using Moq;

namespace DotnetWebApiTutorial.Tests.Services;

public class CategoryServiceTests
{
    private readonly Mock<ICategoryRepository> _repositoryMock = new();
    private readonly Mock<IProductRepository> _productRepositoryMock = new();
    private readonly CategoryService _sut;

    public CategoryServiceTests()
    {
        var config = new TypeAdapterConfig();
        MapsterConfig.RegisterMappings(config);
        IMapper mapper = new Mapper(config);

        // Default: no products reference the category, so existing delete
        // tests continue to exercise the happy path. Tests that need the
        // business-rule branch override this per-test.
        _productRepositoryMock
            .Setup(r => r.ExistsByCategoryIdAsync(It.IsAny<long>()))
            .ReturnsAsync(false);

        _sut = new CategoryService(_repositoryMock.Object, _productRepositoryMock.Object, mapper);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsPaginatedMappedResults()
    {
        var categories = new List<Category>
        {
            new() { Id = 1, CategoryName = "Books" },
            new() { Id = 2, CategoryName = "Electronics" },
        };
        _repositoryMock
            .Setup(r => r.GetAllAsync(2, 5))
            .ReturnsAsync((categories, 12));

        var result = await _sut.GetAllAsync(2, 5);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(1, result.Items[0].Id);
        Assert.Equal("Books", result.Items[0].CategoryName);
        Assert.Equal(2, result.Items[1].Id);
        Assert.Equal("Electronics", result.Items[1].CategoryName);
        Assert.Equal(2, result.Page);
        Assert.Equal(5, result.PageSize);
        Assert.Equal(12, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        _repositoryMock.Verify(r => r.GetAllAsync(2, 5), Times.Once);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsMappedResponse_WhenCategoryExists()
    {
        var category = new Category { Id = 1, CategoryName = "Books" };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(category);

        var result = await _sut.GetByIdAsync(1);

        Assert.Equal(1, result.Id);
        Assert.Equal("Books", result.CategoryName);
    }

    [Fact]
    public async Task GetByIdAsync_ThrowsResourceNotFoundException_WhenCategoryDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Category?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.GetByIdAsync(99));
    }

    [Fact]
    public async Task CreateAsync_MapsPersistsAndReturnsMappedResponse()
    {
        var request = new CategoryRequest("Toys");
        Category? persisted = null;
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Category>()))
            .Callback<Category>(c =>
            {
                c.Id = 7;
                persisted = c;
            })
            .Returns(Task.CompletedTask);

        var result = await _sut.CreateAsync(request);

        Assert.NotNull(persisted);
        Assert.Equal("Toys", persisted!.CategoryName);
        Assert.Equal(7, result.Id);
        Assert.Equal("Toys", result.CategoryName);
        _repositoryMock.Verify(r => r.AddAsync(It.Is<Category>(c => c.CategoryName == "Toys")), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_MapsPersistsAndReturnsMappedResponse_WhenCategoryExists()
    {
        var existing = new Category { Id = 1, CategoryName = "Old Name" };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.UpdateAsync(It.IsAny<Category>())).Returns(Task.CompletedTask);

        var result = await _sut.UpdateAsync(1, new CategoryRequest("New Name"));

        Assert.Equal(1, result.Id);
        Assert.Equal("New Name", result.CategoryName);
        _repositoryMock.Verify(r => r.UpdateAsync(It.Is<Category>(c => c.Id == 1 && c.CategoryName == "New Name")), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsResourceNotFoundException_WhenCategoryDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Category?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.UpdateAsync(99, new CategoryRequest("New Name")));

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Category>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_CallsRepositoryDelete_WhenCategoryExists()
    {
        var existing = new Category { Id = 1, CategoryName = "Books" };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.DeleteAsync(existing)).Returns(Task.CompletedTask);

        await _sut.DeleteAsync(1);

        _repositoryMock.Verify(r => r.DeleteAsync(existing), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_ThrowsResourceNotFoundException_WhenCategoryDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Category?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.DeleteAsync(99));

        _repositoryMock.Verify(r => r.DeleteAsync(It.IsAny<Category>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_ThrowsBusinessRuleException_WhenCategoryStillHasProducts()
    {
        var existing = new Category { Id = 1, CategoryName = "Books" };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _productRepositoryMock.Setup(r => r.ExistsByCategoryIdAsync(1)).ReturnsAsync(true);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeleteAsync(1));

        _repositoryMock.Verify(r => r.DeleteAsync(It.IsAny<Category>()), Times.Never);
    }
}
