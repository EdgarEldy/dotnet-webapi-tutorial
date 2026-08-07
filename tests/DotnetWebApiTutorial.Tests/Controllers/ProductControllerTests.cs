using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DotnetWebApiTutorial.Dtos.Category;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Product;
using DotnetWebApiTutorial.Tests.Infrastructure;

namespace DotnetWebApiTutorial.Tests.Controllers;

public class ProductControllerTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private const string ProductsBaseUrl = "/api/v1/products";
    private const string CategoriesBaseUrl = "/api/v1/categories";
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private static async Task<ApiResponse<T>?> ReadEnvelopeAsync<T>(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<ApiResponse<T>>(await response.Content.ReadAsStringAsync(), SerializerOptions);

    private static async Task<long> CreateCategoryAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync(CategoriesBaseUrl, new CategoryRequest(name));
        var body = await ReadEnvelopeAsync<CategoryResponse>(response);
        return body!.Data!.Id;
    }

    [Fact]
    public async Task FullCrudLifecycle_SucceedsWithApiResponseEnvelope()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var categoryId = await CreateCategoryAsync(client, "Product Lifecycle Category");

        // Create
        var createResponse = await client.PostAsJsonAsync(ProductsBaseUrl, new ProductRequest(categoryId, "Lifecycle Product", 19.99));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var createBody = await ReadEnvelopeAsync<ProductResponse>(createResponse);
        Assert.NotNull(createBody);
        Assert.True(createBody!.Success);
        Assert.NotNull(createBody.Data);
        Assert.Equal("Lifecycle Product", createBody.Data!.ProductName);
        Assert.Equal(categoryId, createBody.Data.CategoryId);
        Assert.Equal(19.99, createBody.Data.UnitPrice);
        Assert.True(createBody.Data.Id > 0);
        var id = createBody.Data.Id;

        // Get by id
        var getResponse = await client.GetAsync($"{ProductsBaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var getBody = await ReadEnvelopeAsync<ProductResponse>(getResponse);
        Assert.NotNull(getBody);
        Assert.True(getBody!.Success);
        Assert.Equal(id, getBody.Data!.Id);
        Assert.Equal("Lifecycle Product", getBody.Data.ProductName);

        // List
        var listResponse = await client.GetAsync($"{ProductsBaseUrl}?page=1&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var listBody = await ReadEnvelopeAsync<PageResponse<ProductResponse>>(listResponse);
        Assert.NotNull(listBody);
        Assert.True(listBody!.Success);
        Assert.Contains(listBody.Data!.Items, p => p.Id == id);

        // Update
        var updateResponse = await client.PutAsJsonAsync($"{ProductsBaseUrl}/{id}", new ProductRequest(categoryId, "Lifecycle Product Updated", 29.99));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updateBody = await ReadEnvelopeAsync<ProductResponse>(updateResponse);
        Assert.NotNull(updateBody);
        Assert.True(updateBody!.Success);
        Assert.Equal(id, updateBody.Data!.Id);
        Assert.Equal("Lifecycle Product Updated", updateBody.Data.ProductName);
        Assert.Equal(29.99, updateBody.Data.UnitPrice);

        // Delete
        var deleteResponse = await client.DeleteAsync($"{ProductsBaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        var deleteBody = await ReadEnvelopeAsync<object?>(deleteResponse);
        Assert.NotNull(deleteBody);
        Assert.True(deleteBody!.Success);

        // Confirm it is gone
        var getAfterDeleteResponse = await client.GetAsync($"{ProductsBaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDeleteResponse.StatusCode);
    }

    [Fact]
    public async Task GetAll_FiltersByCategoryId()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var categoryAId = await CreateCategoryAsync(client, "Filter Category A");
        var categoryBId = await CreateCategoryAsync(client, "Filter Category B");

        var productAResponse = await client.PostAsJsonAsync(ProductsBaseUrl, new ProductRequest(categoryAId, "Product A", 10.00));
        var productBResponse = await client.PostAsJsonAsync(ProductsBaseUrl, new ProductRequest(categoryBId, "Product B", 20.00));
        var productAId = (await ReadEnvelopeAsync<ProductResponse>(productAResponse))!.Data!.Id;
        var productBId = (await ReadEnvelopeAsync<ProductResponse>(productBResponse))!.Data!.Id;

        var response = await client.GetAsync($"{ProductsBaseUrl}?page=1&pageSize=50&categoryId={categoryAId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadEnvelopeAsync<PageResponse<ProductResponse>>(response);
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.Contains(body.Data!.Items, p => p.Id == productAId);
        Assert.DoesNotContain(body.Data.Items, p => p.Id == productBId);
        Assert.All(body.Data.Items, p => Assert.Equal(categoryAId, p.CategoryId));
    }

    [Fact]
    public async Task GetById_ReturnsNotFoundApiResponse_ForUnknownId()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        var response = await client.GetAsync($"{ProductsBaseUrl}/999999");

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

        var response = await client.PutAsJsonAsync($"{ProductsBaseUrl}/999999", new ProductRequest(categoryId, "Doesn't Matter", 9.99));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task Delete_ReturnsNotFoundApiResponse_ForUnknownId()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        var response = await client.DeleteAsync($"{ProductsBaseUrl}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task Create_ReturnsNotFoundApiResponse_WhenCategoryDoesNotExist()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        var response = await client.PostAsJsonAsync(ProductsBaseUrl, new ProductRequest(999999, "Orphan Product", 9.99));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task DeleteCategory_ReturnsUnprocessableEntityApiResponse_WhenCategoryStillHasProducts()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var categoryId = await CreateCategoryAsync(client, "Category With Products");
        var createProductResponse = await client.PostAsJsonAsync(ProductsBaseUrl, new ProductRequest(categoryId, "Blocking Product", 9.99));
        Assert.Equal(HttpStatusCode.Created, createProductResponse.StatusCode);

        var deleteCategoryResponse = await client.DeleteAsync($"{CategoriesBaseUrl}/{categoryId}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, deleteCategoryResponse.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(deleteCategoryResponse);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }
}
