using System.Net;
using System.Text.Json;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Exceptions;
using FluentValidation;

namespace DotnetWebApiTutorial.Middleware;

public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ResourceNotFoundException ex)
        {
            await WriteResponseAsync(context, HttpStatusCode.NotFound, ex.Message);
        }
        catch (ValidationException ex)
        {
            var errors = ex.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

            await WriteResponseAsync(context, HttpStatusCode.BadRequest, "Validation failed", errors);
        }
        catch (BusinessRuleException ex)
        {
            await WriteResponseAsync(context, HttpStatusCode.UnprocessableEntity, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteResponseAsync(context, HttpStatusCode.InternalServerError, "An unexpected error occurred");
        }
    }

    private static Task WriteResponseAsync(HttpContext context, HttpStatusCode statusCode, string message, object? data = null)
    {
        var response = ApiResponse<object?>.Fail(message) with { Data = data };

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)statusCode;

        return context.Response.WriteAsync(JsonSerializer.Serialize(response, SerializerOptions));
    }
}
