using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace DotnetWebApiTutorial.Tests.Repositories;

public class OrderRepositoryTests : IAsyncLifetime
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

    private static async Task<Product> SeedProductAsync(AppDbContext context, long categoryId, string name = "Widget", double unitPrice = 9.99)
    {
        var product = new Product { CategoryId = categoryId, ProductName = name, UnitPrice = unitPrice };
        context.Products.Add(product);
        await context.SaveChangesAsync();
        return product;
    }

    private static async Task<Customer> SeedCustomerAsync(AppDbContext context, string email = "ada@example.com")
    {
        var customer = new Customer
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            Telephone = "555-0001",
            Email = email,
            Address = "1 Analytical Engine Way",
        };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();
        return customer;
    }

    [Fact]
    public async Task GetAllAsync_IncludesCustomerAndProduct()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext);
        var product = await SeedProductAsync(seedContext, categoryId, "Laptop", 999.99);
        var customer = await SeedCustomerAsync(seedContext);
        seedContext.Orders.Add(new Order { CustomerId = customer.Id, ProductId = product.Id, Quantity = 2, Total = 2 * product.UnitPrice });
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new OrderRepository(context);

        var (items, totalCount) = await repository.GetAllAsync(page: 1, pageSize: 10, customerId: null, productId: null);

        Assert.Equal(1, totalCount);
        var order = Assert.Single(items);
        Assert.NotNull(order.Customer);
        Assert.Equal(customer.Id, order.Customer.Id);
        Assert.Equal("Ada", order.Customer.FirstName);
        Assert.NotNull(order.Product);
        Assert.Equal(product.Id, order.Product.Id);
        Assert.Equal("Laptop", order.Product.ProductName);
    }

    [Fact]
    public async Task GetByIdAsync_IncludesCustomerAndProduct()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext);
        var product = await SeedProductAsync(seedContext, categoryId, "Monitor", 199.99);
        var customer = await SeedCustomerAsync(seedContext);
        var order = new Order { CustomerId = customer.Id, ProductId = product.Id, Quantity = 1, Total = product.UnitPrice };
        seedContext.Orders.Add(order);
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new OrderRepository(context);

        var result = await repository.GetByIdAsync(order.Id);

        Assert.NotNull(result);
        Assert.NotNull(result!.Customer);
        Assert.Equal(customer.Id, result.Customer.Id);
        Assert.Equal("Lovelace", result.Customer.LastName);
        Assert.NotNull(result.Product);
        Assert.Equal(product.Id, result.Product.Id);
        Assert.Equal(199.99, result.Product.UnitPrice);
    }

    [Fact]
    public async Task GetAllAsync_FiltersByCustomerId()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext);
        var product = await SeedProductAsync(seedContext, categoryId);
        var customerA = await SeedCustomerAsync(seedContext, "customer-a@example.com");
        var customerB = await SeedCustomerAsync(seedContext, "customer-b@example.com");
        seedContext.Orders.AddRange(
            new Order { CustomerId = customerA.Id, ProductId = product.Id, Quantity = 1, Total = product.UnitPrice },
            new Order { CustomerId = customerA.Id, ProductId = product.Id, Quantity = 2, Total = 2 * product.UnitPrice },
            new Order { CustomerId = customerB.Id, ProductId = product.Id, Quantity = 3, Total = 3 * product.UnitPrice });
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new OrderRepository(context);

        var (customerAItems, customerATotal) = await repository.GetAllAsync(page: 1, pageSize: 10, customerId: customerA.Id, productId: null);
        var (customerBItems, customerBTotal) = await repository.GetAllAsync(page: 1, pageSize: 10, customerId: customerB.Id, productId: null);

        Assert.Equal(2, customerATotal);
        Assert.All(customerAItems, o => Assert.Equal(customerA.Id, o.CustomerId));
        Assert.Equal(1, customerBTotal);
        Assert.All(customerBItems, o => Assert.Equal(customerB.Id, o.CustomerId));
    }

    [Fact]
    public async Task GetAllAsync_FiltersByProductId()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext);
        var productA = await SeedProductAsync(seedContext, categoryId, "Product A", 10.00);
        var productB = await SeedProductAsync(seedContext, categoryId, "Product B", 20.00);
        var customer = await SeedCustomerAsync(seedContext);
        seedContext.Orders.AddRange(
            new Order { CustomerId = customer.Id, ProductId = productA.Id, Quantity = 1, Total = productA.UnitPrice },
            new Order { CustomerId = customer.Id, ProductId = productB.Id, Quantity = 2, Total = 2 * productB.UnitPrice },
            new Order { CustomerId = customer.Id, ProductId = productB.Id, Quantity = 1, Total = productB.UnitPrice });
        await seedContext.SaveChangesAsync();

        await using var context = CreateContext();
        var repository = new OrderRepository(context);

        var (productAItems, productATotal) = await repository.GetAllAsync(page: 1, pageSize: 10, customerId: null, productId: productA.Id);
        var (productBItems, productBTotal) = await repository.GetAllAsync(page: 1, pageSize: 10, customerId: null, productId: productB.Id);

        Assert.Equal(1, productATotal);
        Assert.All(productAItems, o => Assert.Equal(productA.Id, o.ProductId));
        Assert.Equal(2, productBTotal);
        Assert.All(productBItems, o => Assert.Equal(productB.Id, o.ProductId));
    }

    [Fact]
    public async Task AddAsync_ThrowsDbUpdateException_WhenQuantityIsNotPositive()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext);
        var product = await SeedProductAsync(seedContext, categoryId);
        var customer = await SeedCustomerAsync(seedContext);

        await using var context = CreateContext();
        var repository = new OrderRepository(context);
        var order = new Order { CustomerId = customer.Id, ProductId = product.Id, Quantity = 0, Total = 0 };

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(order));
    }

    [Fact]
    public async Task AddAsync_ThrowsDbUpdateException_WhenCustomerDoesNotExist()
    {
        await using var seedContext = CreateContext();
        var categoryId = await SeedCategoryAsync(seedContext);
        var product = await SeedProductAsync(seedContext, categoryId);

        await using var context = CreateContext();
        var repository = new OrderRepository(context);
        var order = new Order { CustomerId = 999999, ProductId = product.Id, Quantity = 1, Total = product.UnitPrice };

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(order));
    }
}
