using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Customer;
using DotnetWebApiTutorial.Services.Interfaces;
using FluentValidation;

namespace DotnetWebApiTutorial.Endpoints;

public static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/customers").WithTags("Customers");

        group.MapGet("/", async (
            ICustomerService customerService,
            int page = 1,
            int pageSize = 10,
            string? search = null) =>
        {
            var result = await customerService.GetAllAsync(page, pageSize, search);

            return Results.Ok(ApiResponse<PageResponse<CustomerResponse>>.Ok(result, "Customers retrieved successfully"));
        }).RequireAuthorization();

        group.MapGet("/{id:long}", async (long id, ICustomerService customerService) =>
        {
            var result = await customerService.GetByIdAsync(id);

            return Results.Ok(ApiResponse<CustomerResponse>.Ok(result, "Customer retrieved successfully"));
        }).RequireAuthorization();

        group.MapPost("/", async (
            CustomerRequest request,
            ICustomerService customerService,
            IValidator<CustomerRequest> validator) =>
        {
            await ValidateAsync(validator, request);

            var result = await customerService.CreateAsync(request);

            return Results.Created($"/api/v1/customers/{result.Id}", ApiResponse<CustomerResponse>.Ok(result, "Customer created successfully"));
        }).RequireAuthorization(policy => policy.RequireRole("Admin"));

        group.MapPut("/{id:long}", async (
            long id,
            CustomerRequest request,
            ICustomerService customerService,
            IValidator<CustomerRequest> validator) =>
        {
            await ValidateAsync(validator, request);

            var result = await customerService.UpdateAsync(id, request);

            return Results.Ok(ApiResponse<CustomerResponse>.Ok(result, "Customer updated successfully"));
        }).RequireAuthorization(policy => policy.RequireRole("Admin"));

        group.MapDelete("/{id:long}", async (long id, ICustomerService customerService) =>
        {
            await customerService.DeleteAsync(id);

            return Results.Ok(ApiResponse<object?>.Ok(null, "Customer deleted successfully"));
        }).RequireAuthorization(policy => policy.RequireRole("Admin"));

        return app;
    }

    // FluentValidation does not run automatically for Minimal API model
    // binding the way it does for [ApiController] Controllers. Validating
    // manually here and throwing FluentValidation.ValidationException lets
    // the failure flow through the same ExceptionHandlingMiddleware pipeline
    // Controllers use, producing an identical 400 ApiResponse envelope
    // instead of a hand-rolled one.
    private static async Task ValidateAsync<T>(IValidator<T> validator, T instance)
    {
        var result = await validator.ValidateAsync(instance);

        if (!result.IsValid)
        {
            throw new ValidationException(result.Errors);
        }
    }
}
