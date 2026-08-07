using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Customer;
using DotnetWebApiTutorial.Tests.Controllers;
using DotnetWebApiTutorial.Tests.Infrastructure;

namespace DotnetWebApiTutorial.Tests.Endpoints;

public class CustomerEndpointsTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private const string BaseUrl = "/api/v1/customers";
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private static async Task<ApiResponse<T>?> ReadEnvelopeAsync<T>(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<ApiResponse<T>>(await response.Content.ReadAsStringAsync(), SerializerOptions);

    [Fact]
    public async Task FullCrudLifecycle_SucceedsWithApiResponseEnvelope()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        // Create
        var createResponse = await client.PostAsJsonAsync(
            BaseUrl,
            new CustomerRequest("Ada", "Lovelace", "555-0001", "ada.lifecycle@example.com", "1 Analytical Engine Way"));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var createBody = await ReadEnvelopeAsync<CustomerResponse>(createResponse);
        Assert.NotNull(createBody);
        Assert.True(createBody!.Success);
        Assert.NotNull(createBody.Data);
        Assert.Equal("Ada", createBody.Data!.FirstName);
        Assert.Equal("ada.lifecycle@example.com", createBody.Data.Email);
        Assert.True(createBody.Data.Id > 0);
        var id = createBody.Data.Id;

        // Get by id
        var getResponse = await client.GetAsync($"{BaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var getBody = await ReadEnvelopeAsync<CustomerResponse>(getResponse);
        Assert.NotNull(getBody);
        Assert.True(getBody!.Success);
        Assert.Equal(id, getBody.Data!.Id);
        Assert.Equal("Lovelace", getBody.Data.LastName);

        // List
        var listResponse = await client.GetAsync($"{BaseUrl}?page=1&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var listBody = await ReadEnvelopeAsync<PageResponse<CustomerResponse>>(listResponse);
        Assert.NotNull(listBody);
        Assert.True(listBody!.Success);
        Assert.Contains(listBody.Data!.Items, c => c.Id == id);

        // Update
        var updateResponse = await client.PutAsJsonAsync(
            $"{BaseUrl}/{id}",
            new CustomerRequest("Ada", "Lovelace-Updated", "555-0002", "ada.lifecycle@example.com", "2 Analytical Engine Way"));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updateBody = await ReadEnvelopeAsync<CustomerResponse>(updateResponse);
        Assert.NotNull(updateBody);
        Assert.True(updateBody!.Success);
        Assert.Equal(id, updateBody.Data!.Id);
        Assert.Equal("Lovelace-Updated", updateBody.Data.LastName);
        Assert.Equal("2 Analytical Engine Way", updateBody.Data.Address);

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
    public async Task GetAll_FiltersBySearchTerm()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var uniqueTag = Guid.NewGuid().ToString("N")[..8];

        var matchingResponse = await client.PostAsJsonAsync(
            BaseUrl,
            new CustomerRequest($"Searchable{uniqueTag}", "Match", "555-1000", $"match.{uniqueTag}@example.com", "Somewhere"));
        var nonMatchingResponse = await client.PostAsJsonAsync(
            BaseUrl,
            new CustomerRequest("Unrelated", "Person", "555-2000", $"unrelated.{uniqueTag}@example.com", "Elsewhere"));

        var matchingId = (await ReadEnvelopeAsync<CustomerResponse>(matchingResponse))!.Data!.Id;
        var nonMatchingId = (await ReadEnvelopeAsync<CustomerResponse>(nonMatchingResponse))!.Data!.Id;

        var response = await client.GetAsync($"{BaseUrl}?page=1&pageSize=50&search=Searchable{uniqueTag}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadEnvelopeAsync<PageResponse<CustomerResponse>>(response);
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.Contains(body.Data!.Items, c => c.Id == matchingId);
        Assert.DoesNotContain(body.Data.Items, c => c.Id == nonMatchingId);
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

        var response = await client.PutAsJsonAsync(
            $"{BaseUrl}/999999",
            new CustomerRequest("Doesn't", "Matter", "555-0000", "doesnt.matter@example.com", "Nowhere"));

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

    [Fact]
    public async Task Create_ReturnsBadRequestApiResponseWithFieldLevelErrors_WhenRequestIsInvalid()
    {
        // This is the case that proves the Minimal API endpoint actually
        // performs its manual IValidator<CustomerRequest>.ValidateAsync call
        // — FluentValidation does not run automatically outside [ApiController]
        // model binding for Minimal APIs, unlike Controllers.
        var client = await factory.CreateAuthenticatedClientAsync("Admin");

        var response = await client.PostAsJsonAsync(
            BaseUrl,
            new CustomerRequest(string.Empty, string.Empty, string.Empty, "not-an-email", string.Empty));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await ReadEnvelopeAsync<JsonElement>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.True(body.Data.TryGetProperty("FirstName", out _));
        Assert.True(body.Data.TryGetProperty("Email", out var emailErrors));
        Assert.Contains(
            emailErrors.EnumerateArray().Select(e => e.GetString()),
            message => message != null && message.Contains("valid", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Create_ReturnsUnprocessableEntityApiResponse_WhenEmailAlreadyExists()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var email = $"duplicate.{Guid.NewGuid():N}@example.com";

        var firstResponse = await client.PostAsJsonAsync(
            BaseUrl,
            new CustomerRequest("First", "Customer", "555-0001", email, "1 First Street"));
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        var secondResponse = await client.PostAsJsonAsync(
            BaseUrl,
            new CustomerRequest("Second", "Customer", "555-0002", email, "2 Second Street"));

        // BusinessRuleException maps to 422 UnprocessableEntity in this
        // codebase's ExceptionHandlingMiddleware.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, secondResponse.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(secondResponse);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task Update_ReturnsUnprocessableEntityApiResponse_WhenEmailBelongsToAnotherCustomer()
    {
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var tag = Guid.NewGuid().ToString("N")[..8];

        var firstResponse = await client.PostAsJsonAsync(
            BaseUrl,
            new CustomerRequest("First", "Customer", "555-0001", $"first.{tag}@example.com", "1 First Street"));
        var secondResponse = await client.PostAsJsonAsync(
            BaseUrl,
            new CustomerRequest("Second", "Customer", "555-0002", $"second.{tag}@example.com", "2 Second Street"));

        var firstId = (await ReadEnvelopeAsync<CustomerResponse>(firstResponse))!.Data!.Id;
        var secondId = (await ReadEnvelopeAsync<CustomerResponse>(secondResponse))!.Data!.Id;

        var updateResponse = await client.PutAsJsonAsync(
            $"{BaseUrl}/{secondId}",
            new CustomerRequest("Second", "Customer", "555-0002", $"first.{tag}@example.com", "2 Second Street"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, updateResponse.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(updateResponse);
        Assert.NotNull(body);
        Assert.False(body!.Success);

        // Sanity: the first customer keeps its own email untouched.
        var firstStillIntact = await client.GetAsync($"{BaseUrl}/{firstId}");
        var firstBody = await ReadEnvelopeAsync<CustomerResponse>(firstStillIntact);
        Assert.Equal($"first.{tag}@example.com", firstBody!.Data!.Email);
    }

    [Fact]
    public async Task Update_Succeeds_WhenEmailIsUnchangedAndBelongsToSameCustomer()
    {
        // The nuance the README explicitly calls out: re-submitting the
        // customer's own current email on update must not be treated as a
        // duplicate.
        var client = await factory.CreateAuthenticatedClientAsync("Admin");
        var email = $"self.{Guid.NewGuid():N}@example.com";

        var createResponse = await client.PostAsJsonAsync(
            BaseUrl,
            new CustomerRequest("Ada", "Lovelace", "555-0001", email, "1 Analytical Engine Way"));
        var id = (await ReadEnvelopeAsync<CustomerResponse>(createResponse))!.Data!.Id;

        var updateResponse = await client.PutAsJsonAsync(
            $"{BaseUrl}/{id}",
            new CustomerRequest("Ada", "Lovelace", "555-0001", email, "2 Analytical Engine Way"));

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var body = await ReadEnvelopeAsync<CustomerResponse>(updateResponse);
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.Equal("2 Analytical Engine Way", body.Data!.Address);
        Assert.Equal(email, body.Data.Email);
    }
}
