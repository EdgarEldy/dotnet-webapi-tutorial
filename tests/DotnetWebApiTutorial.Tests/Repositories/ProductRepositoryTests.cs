using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace DotnetWebApiTutorial.Tests.Repositories;

public class ProductRepositoryTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("dotnet_webapi_tutorial_tests")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

        return new AppDbContext(options);
    }

    private static async Task<long> SeedCategoryAsync(AppDbContext context, string name = "Books")
    {
        var category = new Category { CategoryName = name };
        context.Categories.Add(category);
        await context.SaveChangesAsync();
        return category.Id;
    }

    [Fact]
    public async Task GetAllAsync_ReturnsCorrectPageAndTotalCount()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext);
        seedContext.Products.AddRange(
            Enumerable.Range(1, 25).Select(i => new Product
            {
                CategoryId = categoryId,
                ProductName = $"Product {i:D2}",
                UnitPrice = 9.99,
            }));
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new ProductRepository(context);

        var (firstPageItems, firstPageTotal) = await repository.GetAllAsync(page: 1, pageSize: 10, categoryId: null);
        var (secondPageItems, secondPageTotal) = await repository.GetAllAsync(page: 2, pageSize: 10, categoryId: null);
        var (thirdPageItems, thirdPageTotal) = await repository.GetAllAsync(page: 3, pageSize: 10, categoryId: null);

        Assert.Equal(10, firstPageItems.Count);
        Assert.Equal(10, secondPageItems.Count);
        Assert.Equal(5, thirdPageItems.Count);
        Assert.Equal(25, firstPageTotal);
        Assert.Equal(25, secondPageTotal);
        Assert.Equal(25, thirdPageTotal);

        var firstPageIds = firstPageItems.Select(p => p.Id).ToList();
        var secondPageIds = secondPageItems.Select(p => p.Id).ToList();
        Assert.Empty(firstPageIds.Intersect(secondPageIds));
        Assert.True(firstPageIds.Max() < secondPageIds.Min());
    }

    [Fact]
    public async Task GetAllAsync_FiltersByCategoryId()
    {
        await using var seedContext = CreateContext();
        var booksId = await SeedCategoryAsync(seedContext, "Books");
        var toysId = await SeedCategoryAsync(seedContext, "Toys");
        seedContext.Products.AddRange(
            new Product { CategoryId = booksId, ProductName = "Novel", UnitPrice = 12.00 },
            new Product { CategoryId = booksId, ProductName = "Textbook", UnitPrice = 45.00 },
            new Product { CategoryId = toysId, ProductName = "Robot", UnitPrice = 30.00 });
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new ProductRepository(context);

        var (booksItems, booksTotal) = await repository.GetAllAsync(page: 1, pageSize: 10, categoryId: booksId);
        var (toysItems, toysTotal) = await repository.GetAllAsync(page: 1, pageSize: 10, categoryId: toysId);

        Assert.Equal(2, booksTotal);
        Assert.All(booksItems, p => Assert.Equal(booksId, p.CategoryId));
        Assert.Equal(1, toysTotal);
        Assert.All(toysItems, p => Assert.Equal(toysId, p.CategoryId));
    }

    [Fact]
    public async Task GetByIdAsync_IncludesCategory()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext, "Electronics");
        var product = new Product { CategoryId = categoryId, ProductName = "Laptop", UnitPrice = 999.99 };
        seedContext.Products.Add(product);
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new ProductRepository(context);

        var result = await repository.GetByIdAsync(product.Id);

        Assert.NotNull(result);
        Assert.NotNull(result!.Category);
        Assert.Equal("Electronics", result.Category.CategoryName);
    }

    [Fact]
    public async Task AddAsync_ThrowsDbUpdateException_WhenCategoryDoesNotExist()
    {
        await using var context = CreateContext();
        var repository = new ProductRepository(context);
        var product = new Product { CategoryId = 999999, ProductName = "Orphan", UnitPrice = 5.00 };

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(product));
    }

    [Fact]
    public async Task AddAsync_ThrowsDbUpdateException_WhenUnitPriceIsNotPositive()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext);

        await using var context = CreateContext();
        var repository = new ProductRepository(context);
        var product = new Product { CategoryId = categoryId, ProductName = "Freebie", UnitPrice = 0 };

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(product));
    }

    [Fact]
    public async Task ExistsByCategoryIdAsync_ReturnsTrue_WhenProductsReferenceCategory()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext);
        seedContext.Products.Add(new Product { CategoryId = categoryId, ProductName = "Widget", UnitPrice = 9.99 });
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new ProductRepository(context);

        Assert.True(await repository.ExistsByCategoryIdAsync(categoryId));
    }

    [Fact]
    public async Task ExistsByCategoryIdAsync_ReturnsFalse_WhenNoProductsReferenceCategory()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext);

        await using var context = CreateContext();
        var repository = new ProductRepository(context);

        Assert.False(await repository.ExistsByCategoryIdAsync(categoryId));
    }
}
