using System.Net;
using System.Text.Json;
using DotnetWebApiTutorial.Dtos.Common;

namespace DotnetWebApiTutorial.Tests.Controllers;

public class FallbackTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task UnmatchedRoute_Returns404WithApiResponseEnvelope()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/does-not-exist");
        var body = JsonSerializer.Deserialize<ApiResponse<object?>>(await response.Content.ReadAsStringAsync(), SerializerOptions);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal("Resource not found", body.Message);
    }
}
