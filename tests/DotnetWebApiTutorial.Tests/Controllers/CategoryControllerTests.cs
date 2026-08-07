using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DotnetWebApiTutorial.Dtos.Category;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Tests.Infrastructure;

namespace DotnetWebApiTutorial.Tests.Controllers;

public class CategoryControllerTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private const string BaseUrl = "/api/v1/categories";
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private static async Task<ApiResponse<T>?> ReadEnvelopeAsync<T>(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<ApiResponse<T>>(await response.Content.ReadAsStringAsync(), SerializerOptions);

    [Fact]
    public async Task FullCrudLifecycle_SucceedsWithApiResponseEnvelope()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        // Create
        var createResponse = await client.PostAsJsonAsync(BaseUrl, new CategoryRequest("Lifecycle Category"));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var createBody = await ReadEnvelopeAsync<CategoryResponse>(createResponse);
        Assert.NotNull(createBody);
        Assert.True(createBody!.Success);
        Assert.NotNull(createBody.Data);
        Assert.Equal("Lifecycle Category", createBody.Data!.CategoryName);
        Assert.True(createBody.Data.Id > 0);
        var id = createBody.Data.Id;

        // Get by id
        var getResponse = await client.GetAsync($"{BaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var getBody = await ReadEnvelopeAsync<CategoryResponse>(getResponse);
        Assert.NotNull(getBody);
        Assert.True(getBody!.Success);
        Assert.Equal(id, getBody.Data!.Id);
        Assert.Equal("Lifecycle Category", getBody.Data.CategoryName);

        // List
        var listResponse = await client.GetAsync($"{BaseUrl}?page=1&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var listBody = await ReadEnvelopeAsync<PageResponse<CategoryResponse>>(listResponse);
        Assert.NotNull(listBody);
        Assert.True(listBody!.Success);
        Assert.Contains(listBody.Data!.Items, c => c.Id == id);

        // Update
        var updateResponse = await client.PutAsJsonAsync($"{BaseUrl}/{id}", new CategoryRequest("Lifecycle Category Updated"));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updateBody = await ReadEnvelopeAsync<CategoryResponse>(updateResponse);
        Assert.NotNull(updateBody);
        Assert.True(updateBody!.Success);
        Assert.Equal(id, updateBody.Data!.Id);
        Assert.Equal("Lifecycle Category Updated", updateBody.Data.CategoryName);

        // Delete
        var deleteResponse = await client.DeleteAsync($"{BaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        var deleteBody = await ReadEnvelopeAsync<object?>(deleteResponse);
        Assert.NotNull(deleteBody);
        Assert.True(deleteBody!.Success);

        // Confirm it is gone
        var getAfterDeleteResponse = await client.GetAsync($"{BaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDeleteResponse.StatusCode);
    }

    [Fact]
    public async Task GetById_ReturnsNotFoundApiResponse_ForUnknownId()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        var response = await client.GetAsync($"{BaseUrl}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task Update_ReturnsNotFoundApiResponse_ForUnknownId()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        var response = await client.PutAsJsonAsync($"{BaseUrl}/999999", new CategoryRequest("Doesn't Matter"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task Delete_ReturnsNotFoundApiResponse_ForUnknownId()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        var response = await client.DeleteAsync($"{BaseUrl}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }
}
