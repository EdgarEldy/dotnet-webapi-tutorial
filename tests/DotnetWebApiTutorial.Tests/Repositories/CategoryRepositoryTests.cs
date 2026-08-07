using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace DotnetWebApiTutorial.Tests.Repositories;

public class CategoryRepositoryTests : IAsyncLifetime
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

    [Fact]
    public async Task GetAllAsync_ReturnsCorrectPageAndTotalCount()
    {
        await using var seedContext = CreateContext();
        seedContext.Categories.AddRange(
            Enumerable.Range(1, 25).Select(i => new Category { CategoryName = $"Category {i:D2}" }));
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new CategoryRepository(context);

        var (firstPageItems, firstPageTotal) = await repository.GetAllAsync(page: 1, pageSize: 10);
        var (secondPageItems, secondPageTotal) = await repository.GetAllAsync(page: 2, pageSize: 10);
        var (thirdPageItems, thirdPageTotal) = await repository.GetAllAsync(page: 3, pageSize: 10);

        Assert.Equal(10, firstPageItems.Count);
        Assert.Equal(10, secondPageItems.Count);
        Assert.Equal(5, thirdPageItems.Count);
        Assert.Equal(25, firstPageTotal);
        Assert.Equal(25, secondPageTotal);
        Assert.Equal(25, thirdPageTotal);

        // Pages should not overlap and should be ordered by Id.
        var firstPageIds = firstPageItems.Select(c => c.Id).ToList();
        var secondPageIds = secondPageItems.Select(c => c.Id).ToList();
        Assert.Empty(firstPageIds.Intersect(secondPageIds));
        Assert.True(firstPageIds.Max() < secondPageIds.Min());
    }

    [Fact]
    public async Task AddAsync_ThrowsDbUpdateException_WhenCategoryNameExceedsMaxLength()
    {
        await using var context = CreateContext();
        var repository = new CategoryRepository(context);
        var tooLongName = new string('a', 256);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            repository.AddAsync(new Category { CategoryName = tooLongName }));
    }

    [Fact]
    public async Task AddAsync_ThrowsDbUpdateException_WhenCategoryNameIsNull()
    {
        await using var context = CreateContext();
        var repository = new CategoryRepository(context);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            repository.AddAsync(new Category { CategoryName = null! }));
    }
}
