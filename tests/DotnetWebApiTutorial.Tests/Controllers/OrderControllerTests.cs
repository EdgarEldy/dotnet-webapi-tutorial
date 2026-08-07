using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DotnetWebApiTutorial.Dtos.Category;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Customer;
using DotnetWebApiTutorial.Dtos.Order;
using DotnetWebApiTutorial.Dtos.Product;
using DotnetWebApiTutorial.Tests.Infrastructure;

namespace DotnetWebApiTutorial.Tests.Controllers;

public class OrderControllerTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private const string OrdersBaseUrl = "/api/v1/orders";
    private const string CategoriesBaseUrl = "/api/v1/categories";
    private const string ProductsBaseUrl = "/api/v1/products";
    private const string CustomersBaseUrl = "/api/v1/customers";
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private static int _emailCounter;

    private static async Task<ApiResponse<T>?> ReadEnvelopeAsync<T>(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<ApiResponse<T>>(await response.Content.ReadAsStringAsync(), SerializerOptions);

    private static async Task<long> CreateCategoryAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync(CategoriesBaseUrl, new CategoryRequest(name));
        var body = await ReadEnvelopeAsync<CategoryResponse>(response);
        return body!.Data!.Id;
    }

    private static async Task<ProductResponse> CreateProductAsync(HttpClient client, long categoryId, string name, double unitPrice)
    {
        var response = await client.PostAsJsonAsync(ProductsBaseUrl, new ProductRequest(categoryId, name, unitPrice));
        var body = await ReadEnvelopeAsync<ProductResponse>(response);
        return body!.Data!;
    }

    private static async Task<long> CreateCustomerAsync(HttpClient client, string firstName = "Ada")
    {
        var email = $"{firstName.ToLowerInvariant()}-{Interlocked.Increment(ref _emailCounter)}@example.com";
        var response = await client.PostAsJsonAsync(
            CustomersBaseUrl,
            new CustomerRequest(firstName, "Lovelace", "555-0001", email, "1 Analytical Engine Way"));
        var body = await ReadEnvelopeAsync<CustomerResponse>(response);
        return body!.Data!.Id;
    }

    [Fact]
    public async Task FullCrudLifecycle_SucceedsWithApiResponseEnvelope()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var categoryId = await CreateCategoryAsync(client, "Order Lifecycle Category");
        var product = await CreateProductAsync(client, categoryId, "Lifecycle Product", 19.99);
        var customerId = await CreateCustomerAsync(client, "Lifecycle");
        var product2 = await CreateProductAsync(client, categoryId, "Lifecycle Product 2", 5.00);

        // Create
        var createResponse = await client.PostAsJsonAsync(OrdersBaseUrl, new OrderRequest(customerId, product.Id, 3));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var createBody = await ReadEnvelopeAsync<OrderResponse>(createResponse);
        Assert.NotNull(createBody);
        Assert.True(createBody!.Success);
        Assert.NotNull(createBody.Data);
        Assert.Equal(customerId, createBody.Data!.CustomerId);
        Assert.Equal(product.Id, createBody.Data.ProductId);
        Assert.Equal(3, createBody.Data.Quantity);
        Assert.Equal(3 * product.UnitPrice, createBody.Data.Total);
        Assert.True(createBody.Data.Id > 0);
        var id = createBody.Data.Id;

        // Get by id
        var getResponse = await client.GetAsync($"{OrdersBaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var getBody = await ReadEnvelopeAsync<OrderResponse>(getResponse);
        Assert.NotNull(getBody);
        Assert.True(getBody!.Success);
        Assert.Equal(id, getBody.Data!.Id);
        Assert.Equal(3, getBody.Data.Quantity);

        // List
        var listResponse = await client.GetAsync($"{OrdersBaseUrl}?page=1&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var listBody = await ReadEnvelopeAsync<PageResponse<OrderResponse>>(listResponse);
        Assert.NotNull(listBody);
        Assert.True(listBody!.Success);
        Assert.Contains(listBody.Data!.Items, o => o.Id == id);

        // Update (change quantity and product to prove Total is recomputed)
        var updateResponse = await client.PutAsJsonAsync($"{OrdersBaseUrl}/{id}", new OrderRequest(customerId, product2.Id, 4));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updateBody = await ReadEnvelopeAsync<OrderResponse>(updateResponse);
        Assert.NotNull(updateBody);
        Assert.True(updateBody!.Success);
        Assert.Equal(id, updateBody.Data!.Id);
        Assert.Equal(product2.Id, updateBody.Data.ProductId);
        Assert.Equal(4, updateBody.Data.Quantity);
        Assert.Equal(4 * product2.UnitPrice, updateBody.Data.Total);

        // Delete
        var deleteResponse = await client.DeleteAsync($"{OrdersBaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        var deleteBody = await ReadEnvelopeAsync<object?>(deleteResponse);
        Assert.NotNull(deleteBody);
        Assert.True(deleteBody!.Success);

        // Confirm it is gone
        var getAfterDeleteResponse = await client.GetAsync($"{OrdersBaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDeleteResponse.StatusCode);
    }

    [Fact]
    public async Task Create_StoresCorrectComputedTotal()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var categoryId = await CreateCategoryAsync(client, "Total Computation Category");
        var product = await CreateProductAsync(client, categoryId, "Priced Product", 12.50);
        var customerId = await CreateCustomerAsync(client, "Total");

        var response = await client.PostAsJsonAsync(OrdersBaseUrl, new OrderRequest(customerId, product.Id, 6));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadEnvelopeAsync<OrderResponse>(response);
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.Equal(6 * product.UnitPrice, body.Data!.Total);
    }

    [Fact]
    public async Task GetAll_FiltersByCustomerIdAndProductId()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var categoryId = await CreateCategoryAsync(client, "Filter Category");
        var productA = await CreateProductAsync(client, categoryId, "Filter Product A", 10.00);
        var productB = await CreateProductAsync(client, categoryId, "Filter Product B", 20.00);
        var customerA = await CreateCustomerAsync(client, "FilterA");
        var customerB = await CreateCustomerAsync(client, "FilterB");

        var orderAResponse = await client.PostAsJsonAsync(OrdersBaseUrl, new OrderRequest(customerA, productA.Id, 1));
        var orderBResponse = await client.PostAsJsonAsync(OrdersBaseUrl, new OrderRequest(customerB, productB.Id, 1));
        var orderAId = (await ReadEnvelopeAsync<OrderResponse>(orderAResponse))!.Data!.Id;
        var orderBId = (await ReadEnvelopeAsync<OrderResponse>(orderBResponse))!.Data!.Id;

        var byCustomerResponse = await client.GetAsync($"{OrdersBaseUrl}?page=1&pageSize=50&customerId={customerA}");
        Assert.Equal(HttpStatusCode.OK, byCustomerResponse.StatusCode);
        var byCustomerBody = await ReadEnvelopeAsync<PageResponse<OrderResponse>>(byCustomerResponse);
        Assert.NotNull(byCustomerBody);
        Assert.Contains(byCustomerBody!.Data!.Items, o => o.Id == orderAId);
        Assert.DoesNotContain(byCustomerBody.Data.Items, o => o.Id == orderBId);

        var byProductResponse = await client.GetAsync($"{OrdersBaseUrl}?page=1&pageSize=50&productId={productB.Id}");
        Assert.Equal(HttpStatusCode.OK, byProductResponse.StatusCode);
        var byProductBody = await ReadEnvelopeAsync<PageResponse<OrderResponse>>(byProductResponse);
        Assert.NotNull(byProductBody);
        Assert.Contains(byProductBody!.Data!.Items, o => o.Id == orderBId);
        Assert.DoesNotContain(byProductBody.Data.Items, o => o.Id == orderAId);
    }

    [Fact]
    public async Task Create_ReturnsNotFoundApiResponse_WhenCustomerDoesNotExist()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var categoryId = await CreateCategoryAsync(client, "Unknown Customer Category");
        var product = await CreateProductAsync(client, categoryId, "Unknown Customer Product", 9.99);

        var response = await client.PostAsJsonAsync(OrdersBaseUrl, new OrderRequest(999999, product.Id, 1));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task Create_ReturnsNotFoundApiResponse_WhenProductDoesNotExist()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var customerId = await CreateCustomerAsync(client, "UnknownProduct");

        var response = await client.PostAsJsonAsync(OrdersBaseUrl, new OrderRequest(customerId, 999999, 1));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task GetById_ReturnsNotFoundApiResponse_ForUnknownId()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        var response = await client.GetAsync($"{OrdersBaseUrl}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task Update_ReturnsNotFoundApiResponse_ForUnknownId()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var categoryId = await CreateCategoryAsync(client, "Update NotFound Category");
        var product = await CreateProductAsync(client, categoryId, "Update NotFound Product", 9.99);
        var customerId = await CreateCustomerAsync(client, "UpdateNotFound");

        var response = await client.PutAsJsonAsync($"{OrdersBaseUrl}/999999", new OrderRequest(customerId, product.Id, 1));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task Delete_ReturnsNotFoundApiResponse_ForUnknownId()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        var response = await client.DeleteAsync($"{OrdersBaseUrl}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }
}
