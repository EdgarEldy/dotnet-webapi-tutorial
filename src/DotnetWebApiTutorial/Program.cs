using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Endpoints;
using DotnetWebApiTutorial.Mapping;
using DotnetWebApiTutorial.Middleware;
using DotnetWebApiTutorial.Repositories.Implementations;
using DotnetWebApiTutorial.Repositories.Interfaces;
using DotnetWebApiTutorial.Services.Implementations;
using DotnetWebApiTutorial.Services.Interfaces;
using FluentValidation;
using FluentValidation.AspNetCore;
using Mapster;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Database — registration skipped under the "Testing" environment so
// WebApplicationFactory-based tests can register an in-memory provider
// instead without ending up with two EF Core providers in the same
// service collection (which EF Core rejects outright).
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
}

// Controllers + FluentValidation
builder.Services.AddControllers();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddFluentValidationAutoValidation();

// Repositories and services
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();

// Mapster
var mapsterConfig = TypeAdapterConfig.GlobalSettings;
MapsterConfig.RegisterMappings(mapsterConfig);
builder.Services.AddSingleton(mapsterConfig);
builder.Services.AddScoped<IMapper, ServiceMapper>();

// Swagger — Bearer security scheme wired up now so the "Authorize" button is
// ready once feature/auth issues real JWTs; no authentication is enforced yet.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "DotnetWebApiTutorial", Version = "v1" });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter a valid JWT Bearer token (e.g. \"Bearer {token}\")."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        { new OpenApiSecuritySchemeReference("Bearer", document, null), new List<string>() }
    });
});

// Health checks
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(name: "database");

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapControllers();

app.MapCustomerEndpoints();

app.MapHealthChecks("/health");

app.MapFallback(async context =>
{
    context.Response.ContentType = "application/json";
    context.Response.StatusCode = StatusCodes.Status404NotFound;
    await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail("Resource not found"));
});

app.Run();

public partial class Program
{
}
