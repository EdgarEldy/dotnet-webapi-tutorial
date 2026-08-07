using System.Text.Json;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Middleware;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace DotnetWebApiTutorial.Tests.Middleware;

public class ExceptionHandlingMiddlewareTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private static async Task<(int StatusCode, ApiResponse<JsonElement>? Body)> InvokeAsync(RequestDelegate next)
    {
        var middleware = new ExceptionHandlingMiddleware(next, NullLogger<ExceptionHandlingMiddleware>.Instance);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(context.Response.Body);
        var json = await reader.ReadToEndAsync();
        var body = JsonSerializer.Deserialize<ApiResponse<JsonElement>>(json, SerializerOptions);

        return (context.Response.StatusCode, body);
    }

    [Fact]
    public async Task ResourceNotFoundException_MapsTo404()
    {
        var (statusCode, body) = await InvokeAsync(_ => throw new ResourceNotFoundException("Category 1 not found"));

        Assert.Equal(StatusCodes.Status404NotFound, statusCode);
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal("Category 1 not found", body.Message);
    }

    [Fact]
    public async Task ValidationException_MapsTo400WithFieldLevelErrors()
    {
        var failures = new[]
        {
            new ValidationFailure("CategoryName", "CategoryName must not be empty"),
        };

        var (statusCode, body) = await InvokeAsync(_ => throw new ValidationException(failures));

        Assert.Equal(StatusCodes.Status400BadRequest, statusCode);
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.True(body.Data.TryGetProperty("CategoryName", out var fieldErrors));
        Assert.Contains("CategoryName must not be empty", fieldErrors.EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task BusinessRuleException_MapsTo422()
    {
        var (statusCode, body) = await InvokeAsync(_ => throw new BusinessRuleException("Category still has products"));

        Assert.Equal(StatusCodes.Status422UnprocessableEntity, statusCode);
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal("Category still has products", body.Message);
    }

    [Fact]
    public async Task UnhandledException_MapsTo500()
    {
        var (statusCode, body) = await InvokeAsync(_ => throw new InvalidOperationException("boom"));

        Assert.Equal(StatusCodes.Status500InternalServerError, statusCode);
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal("An unexpected error occurred", body.Message);
    }
}
