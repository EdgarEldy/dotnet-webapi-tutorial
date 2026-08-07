using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace DotnetWebApiTutorial.Tests.Repositories;

public class CustomerRepositoryTests : IAsyncLifetime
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
        seedContext.Customers.AddRange(
            Enumerable.Range(1, 25).Select(i => new Customer
            {
                FirstName = $"First{i:D2}",
                LastName = $"Last{i:D2}",
                Telephone = $"555-{i:D4}",
                Email = $"customer{i:D2}@example.com",
                Address = $"{i} Test Street",
            }));
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new CustomerRepository(context);

        var (firstPageItems, firstPageTotal) = await repository.GetAllAsync(page: 1, pageSize: 10, search: null);
        var (secondPageItems, secondPageTotal) = await repository.GetAllAsync(page: 2, pageSize: 10, search: null);
        var (thirdPageItems, thirdPageTotal) = await repository.GetAllAsync(page: 3, pageSize: 10, search: null);

        Assert.Equal(10, firstPageItems.Count);
        Assert.Equal(10, secondPageItems.Count);
        Assert.Equal(5, thirdPageItems.Count);
        Assert.Equal(25, firstPageTotal);
        Assert.Equal(25, secondPageTotal);
        Assert.Equal(25, thirdPageTotal);

        var firstPageIds = firstPageItems.Select(c => c.Id).ToList();
        var secondPageIds = secondPageItems.Select(c => c.Id).ToList();
        Assert.Empty(firstPageIds.Intersect(secondPageIds));
        Assert.True(firstPageIds.Max() < secondPageIds.Min());
    }

    [Fact]
    public async Task GetAllAsync_FiltersByFirstOrLastNameCaseInsensitively()
    {
        await using var seedContext = CreateContext();
        seedContext.Customers.AddRange(
            new Customer { FirstName = "Ada", LastName = "Lovelace", Telephone = "555-0001", Email = "ada@example.com", Address = "1 Analytical Engine Way" },
            new Customer { FirstName = "Alan", LastName = "Turing", Telephone = "555-0002", Email = "alan@example.com", Address = "2 Bletchley Park" },
            new Customer { FirstName = "Grace", LastName = "Hopper", Telephone = "555-0003", Email = "grace@example.com", Address = "3 Compiler Lane" });
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new CustomerRepository(context);

        var (byFirstName, firstNameTotal) = await repository.GetAllAsync(page: 1, pageSize: 10, search: "ADA");
        var (byLastName, lastNameTotal) = await repository.GetAllAsync(page: 1, pageSize: 10, search: "turing");
        var (byPartial, partialTotal) = await repository.GetAllAsync(page: 1, pageSize: 10, search: "a");

        Assert.Equal(1, firstNameTotal);
        Assert.Equal("Ada", byFirstName[0].FirstName);

        Assert.Equal(1, lastNameTotal);
        Assert.Equal("Turing", byLastName[0].LastName);

        // "a" matches Ada, Alan (first or last name contains "a") and Grace
        // (first name "Grace" contains "a", even though last name "Hopper" does not).
        Assert.Equal(3, partialTotal);
        Assert.All(byPartial, c =>
            Assert.True(c.FirstName.ToLower().Contains('a') || c.LastName.ToLower().Contains('a')));
    }

    [Fact]
    public async Task GetAllAsync_ReturnsNoResults_WhenSearchTermMatchesNothing()
    {
        await using var seedContext = CreateContext();
        seedContext.Customers.Add(new Customer { FirstName = "Ada", LastName = "Lovelace", Telephone = "555-0001", Email = "ada@example.com", Address = "1 Analytical Engine Way" });
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new CustomerRepository(context);

        var (items, total) = await repository.GetAllAsync(page: 1, pageSize: 10, search: "nonexistent");

        Assert.Empty(items);
        Assert.Equal(0, total);
    }

    [Fact]
    public async Task GetByEmailAsync_ReturnsCustomer_WhenEmailExists()
    {
        await using var seedContext = CreateContext();
        var customer = new Customer { FirstName = "Ada", LastName = "Lovelace", Telephone = "555-0001", Email = "ada@example.com", Address = "1 Analytical Engine Way" };
        seedContext.Customers.Add(customer);
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new CustomerRepository(context);

        var result = await repository.GetByEmailAsync("ada@example.com");

        Assert.NotNull(result);
        Assert.Equal(customer.Id, result!.Id);
    }

    [Fact]
    public async Task AddAsync_ThrowsDbUpdateException_WhenEmailAlreadyExists()
    {
        await using var seedContext = CreateContext();
        seedContext.Customers.Add(new Customer
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            Telephone = "555-0001",
            Email = "duplicate@example.com",
            Address = "1 Analytical Engine Way",
        });
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new CustomerRepository(context);
        var duplicate = new Customer
        {
            FirstName = "Someone",
            LastName = "Else",
            Telephone = "555-9999",
            Email = "duplicate@example.com",
            Address = "Elsewhere",
        };

        // Backstop test: the unique index on Email (CustomerConfiguration)
        // must reject a duplicate at the database level even if a caller
        // bypassed the service-layer uniqueness check.
        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(duplicate));
    }

    [Fact]
    public async Task AddAsync_ThrowsDbUpdateException_WhenRequiredFieldIsNull()
    {
        await using var context = CreateContext();
        var repository = new CustomerRepository(context);
        var invalid = new Customer
        {
            FirstName = null!,
            LastName = "Lovelace",
            Telephone = "555-0001",
            Email = "ada@example.com",
            Address = "1 Analytical Engine Way",
        };

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(invalid));
    }
}
