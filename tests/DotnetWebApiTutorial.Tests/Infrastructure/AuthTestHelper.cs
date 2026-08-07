using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DotnetWebApiTutorial.Dtos.Auth;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Models.Identity;
using DotnetWebApiTutorial.Tests.Controllers;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace DotnetWebApiTutorial.Tests.Infrastructure;

/// <summary>
/// Shared helpers for E2E tests that need a real, logged-in user (as opposed
/// to <see cref="Controllers.AuthControllerTests"/>, which drives the actual
/// register/confirm/login flow end to end). These helpers still create users
/// through <see cref="UserManager{TUser}.CreateAsync"/> — never a hand-rolled
/// SQL insert — so passwords are hashed exactly the way the real app hashes
/// them; they only shortcut the *email confirmation* step (by setting
/// <see cref="AppUser.EmailConfirmed"/> directly before the user is created)
/// since these tests are about authorization, not the confirmation flow.
/// </summary>
public static class AuthTestHelper
{
    private const string Password = "Sup3r$ecretPassw0rd!";
    private static int _counter;

    /// <summary>
    /// Creates a brand-new, email-confirmed user in the given role, logs
    /// them in through the real <c>POST /api/v1/auth/login</c> endpoint, and
    /// returns an <see cref="HttpClient"/> with the resulting JWT already
    /// attached as a Bearer token.
    /// </summary>
    public static async Task<HttpClient> CreateAuthenticatedClientAsync(
        this CustomWebApplicationFactory factory,
        string role)
    {
        var email = await factory.CreateConfirmedUserAsync(role);

        var client = factory.CreateClient();
        var token = await factory.LoginAndGetTokenAsync(client, email, Password);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return client;
    }

    /// <summary>
    /// Creates a brand-new, email-confirmed user in the given role directly
    /// through <see cref="UserManager{TUser}"/> (real password hashing, no
    /// SQL bypass) and returns the email address it was registered with.
    /// </summary>
    public static async Task<string> CreateConfirmedUserAsync(this CustomWebApplicationFactory factory, string role)
    {
        var email = $"{role.ToLowerInvariant()}-{Interlocked.Increment(ref _counter)}-{Guid.NewGuid():N}@example.com";

        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

        // Defensive: Program.cs seeds "Admin"/"User" at host startup, but
        // guard against it anyway rather than assume ordering.
        if (!await roleManager.RoleExistsAsync(role))
        {
            var roleResult = await roleManager.CreateAsync(new AppRole { Name = role });
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to create role '{role}': {string.Join(" ", roleResult.Errors.Select(e => e.Description))}");
            }
        }

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            FirstName = "Test",
            LastName = role,
            EmailConfirmed = true
        };

        var createResult = await userManager.CreateAsync(user, Password);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to create test user '{email}': {string.Join(" ", createResult.Errors.Select(e => e.Description))}");
        }

        var addToRoleResult = await userManager.AddToRoleAsync(user, role);
        if (!addToRoleResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to add test user '{email}' to role '{role}': {string.Join(" ", addToRoleResult.Errors.Select(e => e.Description))}");
        }

        return email;
    }

    public static async Task<string> LoginAndGetTokenAsync(
        this CustomWebApplicationFactory factory,
        HttpClient client,
        string email,
        string password = Password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();

        var body = JsonSerializer.Deserialize<ApiResponse<AuthResponse>>(
            await response.Content.ReadAsStringAsync(),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        return body?.Data?.Token ?? throw new InvalidOperationException("Login did not return a token.");
    }
}
