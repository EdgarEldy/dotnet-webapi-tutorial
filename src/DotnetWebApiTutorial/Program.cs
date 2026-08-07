using System.Text;
using System.Text.Json;
using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Endpoints;
using DotnetWebApiTutorial.Mapping;
using DotnetWebApiTutorial.Middleware;
using DotnetWebApiTutorial.Models.Identity;
using DotnetWebApiTutorial.Repositories.Implementations;
using DotnetWebApiTutorial.Repositories.Interfaces;
using DotnetWebApiTutorial.Services.Implementations;
using DotnetWebApiTutorial.Services.Interfaces;
using FluentValidation;
using FluentValidation.AspNetCore;
using Mapster;
using MapsterMapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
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

// [ApiController]'s automatic model-state validation (triggered by
// AddFluentValidationAutoValidation() populating ModelState with
// FluentValidation errors) short-circuits before the action method or
// ExceptionHandlingMiddleware ever run, so it must be reconfigured here to
// produce the exact same ApiResponse<object?> envelope that
// ExceptionHandlingMiddleware produces for a FluentValidation.ValidationException
// — otherwise Controller-style 400s (Category/Product/Order/Auth) would leak
// the framework's default ValidationProblemDetails shape instead.
var apiResponseSerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value!.Errors.Select(error => error.ErrorMessage).ToArray());

        var response = ApiResponse<object?>.Fail("Validation failed") with { Data = errors };

        return new JsonResult(response, apiResponseSerializerOptions)
        {
            StatusCode = StatusCodes.Status400BadRequest
        };
    };
});

// Repositories and services
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<IAuthService, AuthService>();

// ASP.NET Core Identity — RequireConfirmedEmail gates sign-in (LoginAsync),
// not account creation, so newly registered users exist but can't log in
// until they confirm via the emailed token.
builder.Services
    .AddIdentityCore<AppUser>(options =>
    {
        options.SignIn.RequireConfirmedEmail = true;
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<AppRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

// JWT Bearer authentication
var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtKey = jwtSection["Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSection["Issuer"],
            ValidateAudience = true,
            ValidAudience = jwtSection["Audience"],
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

// [Authorize(Roles = "Admin")]/[Authorize] work out of the box with the
// built-in role claim handling AddAuthorization() wires up — no custom
// named policies needed for this tutorial's simple role-based rules.
builder.Services.AddAuthorization();

// Mapster
var mapsterConfig = TypeAdapterConfig.GlobalSettings;
MapsterConfig.RegisterMappings(mapsterConfig);
builder.Services.AddSingleton(mapsterConfig);
builder.Services.AddScoped<IMapper, ServiceMapper>();

// Swagger — the Bearer security scheme feeds the "Authorize" button, which
// now attaches real JWTs (issued by AuthService) to requests; authentication
// and authorization are enforced by the middleware pipeline below.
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

// Role seeding — [Authorize(Roles = "Admin")] is meaningless if the "Admin"
// role row never exists in AspNetRoles. Runs once at startup, scoped
// because RoleManager is a scoped service.
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

    foreach (var roleName in new[] { "Admin", "User" })
    {
        if (!await roleManager.RoleExistsAsync(roleName))
        {
            await roleManager.CreateAsync(new AppRole { Name = roleName });
        }
    }
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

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
