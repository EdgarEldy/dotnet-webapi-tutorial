using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Dtos.Category;
using DotnetWebApiTutorial.Models.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Identity;
using Testcontainers.PostgreSql;

namespace DotnetWebApiTutorial.Tests.Repositories;

/// <summary>
/// Integration-layer coverage for the Identity/JWT plumbing added by
/// feature/auth, against a real PostgreSQL instance (Testcontainers) rather
/// than mocks — per the README's task list:
///   - role assignment persists in AspNetUserRoles
///   - a raw JWT issued directly against the app's known signing key is
///     accepted/rejected by protected routes based on its role claim,
///     without needing to drive a real register/login flow (that full flow
///     is covered separately by the E2E AuthControllerTests)
/// </summary>
public class AuthIdentityTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("dotnet_webapi_tutorial_auth_tests")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    private WebApplicationFactory<Program>? _factory;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _postgres.DisposeAsync();
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

        return new AppDbContext(options);
    }

    // A real host is needed here (rather than a bare ServiceCollection) so
    // that Program.cs's own Identity/JWT wiring — and its "Admin"/"User"
    // role-seeding step — run exactly as they do in production, pointed at
    // the Testcontainers Postgres instance instead of InMemory.
    private WebApplicationFactory<Program> CreateFactory()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureServices(services =>
            {
                // Program.cs skips its own AddDbContext under the "Testing"
                // environment (see CustomWebApplicationFactory), so this is
                // the only AppDbContext registration — pointed at the real
                // Testcontainers Postgres instance rather than InMemory.
                services.AddDbContext<AppDbContext>(options => options.UseNpgsql(_postgres.GetConnectionString()));
            });
        });

        return _factory;
    }

    [Fact]
    public async Task AddToRoleAsync_PersistsRoleAssignment_InAspNetUserRoles()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        // Identity's default token providers (used to generate/validate
        // email confirmation & password reset tokens) depend on
        // IDataProtectionProvider; Program.cs gets this for free from the
        // ASP.NET Core host, but a bare ServiceCollection needs it added
        // explicitly.
        services.AddDataProtection();
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(_postgres.GetConnectionString()));
        services
            .AddIdentityCore<AppUser>()
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

        var roleName = $"IntegrationRole-{Guid.NewGuid():N}";
        var email = $"role-assignment-{Guid.NewGuid():N}@example.com";

        var roleResult = await roleManager.CreateAsync(new AppRole { Name = roleName });
        Assert.True(roleResult.Succeeded, string.Join(" ", roleResult.Errors.Select(e => e.Description)));

        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true };
        var createResult = await userManager.CreateAsync(user, "Sup3r$ecretPassw0rd!");
        Assert.True(createResult.Succeeded, string.Join(" ", createResult.Errors.Select(e => e.Description)));

        var addToRoleResult = await userManager.AddToRoleAsync(user, roleName);
        Assert.True(addToRoleResult.Succeeded, string.Join(" ", addToRoleResult.Errors.Select(e => e.Description)));

        // Assert the assignment actually round-trips through the real
        // AspNetUserRoles join table in Postgres, not just through
        // UserManager's own in-process view of it.
        await using var context = CreateContext();
        var role = await context.Roles.SingleAsync(r => r.Name == roleName);
        var persisted = await context.UserRoles
            .AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == role.Id);

        Assert.True(persisted);
        Assert.True(await userManager.IsInRoleAsync(user, roleName));
    }

    [Fact]
    public async Task ProtectedEndpoint_AcceptsJwt_WhenRoleClaimMatches_AndRejects_WhenItDoesNot()
    {
        var factory = CreateFactory();
        var configuration = factory.Services.GetRequiredService<IConfiguration>();

        var adminClient = factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", BuildRawJwt(configuration, "raw-admin-user", "Admin"));

        var adminResponse = await adminClient.PostAsJsonAsync(
            "/api/v1/categories",
            new CategoryRequest($"Raw JWT Category {Guid.NewGuid():N}"));

        Assert.Equal(HttpStatusCode.Created, adminResponse.StatusCode);

        var userClient = factory.CreateClient();
        userClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", BuildRawJwt(configuration, "raw-plain-user", "User"));

        var userResponse = await userClient.PostAsJsonAsync(
            "/api/v1/categories",
            new CategoryRequest($"Should Be Rejected {Guid.NewGuid():N}"));

        // A syntactically/cryptographically valid JWT whose role claim
        // doesn't satisfy [Authorize(Roles = "Admin")] must be rejected with
        // 403 (authenticated, but not authorized) rather than 401.
        Assert.Equal(HttpStatusCode.Forbidden, userResponse.StatusCode);

        var anonymousClient = factory.CreateClient();
        var anonymousResponse = await anonymousClient.GetAsync("/api/v1/orders");

        // No token at all on a route that requires any authenticated user
        // ([Authorize] on OrderController) must be rejected with 401.
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
    }

    // Builds a JWT independently of AuthService, directly against the same
    // Jwt:Key/Issuer/Audience configuration the running app validates
    // against — proving the JWT bearer configuration itself (not just
    // AuthService's own token issuance) accepts/rejects tokens correctly.
    private static string BuildRawJwt(IConfiguration configuration, string userId, string role)
    {
        var jwtSection = configuration.GetSection("Jwt");
        var key = jwtSection["Key"]!;
        var issuer = jwtSection["Issuer"];
        var audience = jwtSection["Audience"];

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId),
            new Claim(JwtRegisteredClaimNames.Email, $"{userId}@example.com"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, role)
        };

        var signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: signingCredentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
