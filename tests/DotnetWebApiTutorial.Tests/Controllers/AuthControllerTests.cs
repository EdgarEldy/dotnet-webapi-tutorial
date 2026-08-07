using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DotnetWebApiTutorial.Dtos.Auth;
using DotnetWebApiTutorial.Dtos.Category;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Tests.Infrastructure;

namespace DotnetWebApiTutorial.Tests.Controllers;

public class AuthControllerTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private const string BaseUrl = "/api/v1/auth";
    private const string Password = "Sup3r$ecretPassw0rd!";
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private static async Task<ApiResponse<T>?> ReadEnvelopeAsync<T>(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<ApiResponse<T>>(await response.Content.ReadAsStringAsync(), SerializerOptions);

    private static string UniqueEmail(string tag) => $"{tag}-{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task RegisterConfirmLogin_FullFlow_Succeeds()
    {
        var client = factory.CreateClient();
        var emailSender = factory.GetFakeEmailSender();
        var email = UniqueEmail("register-confirm-login");

        // Register
        var registerResponse = await client.PostAsJsonAsync(
            $"{BaseUrl}/register",
            new RegisterRequest("Ada", "Lovelace", email, Password));
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        var registerBody = await ReadEnvelopeAsync<object?>(registerResponse);
        Assert.NotNull(registerBody);
        Assert.True(registerBody!.Success);

        // The confirmation email was captured by the fake sender, not sent
        // over real SMTP.
        var confirmationEmail = emailSender.LastMessageTo(email);
        Assert.NotNull(confirmationEmail);
        Assert.Contains("confirm-email", confirmationEmail!.HtmlBody);
        var confirmationToken = confirmationEmail.ExtractToken();

        // Login fails while the account is unconfirmed.
        var loginBeforeConfirmResponse = await client.PostAsJsonAsync(
            $"{BaseUrl}/login",
            new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, loginBeforeConfirmResponse.StatusCode);
        var loginBeforeConfirmBody = await ReadEnvelopeAsync<object?>(loginBeforeConfirmResponse);
        Assert.NotNull(loginBeforeConfirmBody);
        Assert.False(loginBeforeConfirmBody!.Success);

        // Confirm email with the captured token.
        var confirmResponse = await client.PostAsJsonAsync(
            $"{BaseUrl}/confirm-email",
            new ConfirmEmailRequest(email, confirmationToken));
        Assert.Equal(HttpStatusCode.OK, confirmResponse.StatusCode);
        var confirmBody = await ReadEnvelopeAsync<object?>(confirmResponse);
        Assert.NotNull(confirmBody);
        Assert.True(confirmBody!.Success);

        // Login now succeeds.
        var loginResponse = await client.PostAsJsonAsync($"{BaseUrl}/login", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var loginBody = await ReadEnvelopeAsync<AuthResponse>(loginResponse);
        Assert.NotNull(loginBody);
        Assert.True(loginBody!.Success);
        Assert.False(string.IsNullOrWhiteSpace(loginBody.Data!.Token));
        Assert.Equal(email, loginBody.Data.Email);
        Assert.Contains("User", loginBody.Data.Roles);

        // The token authenticates GET /api/v1/auth/me.
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody.Data.Token);
        var meResponse = await client.GetAsync($"{BaseUrl}/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        var meBody = await ReadEnvelopeAsync<UserProfileResponse>(meResponse);
        Assert.NotNull(meBody);
        Assert.True(meBody!.Success);
        Assert.Equal(email, meBody.Data!.Email);
        Assert.True(meBody.Data.EmailConfirmed);
    }

    [Fact]
    public async Task Login_Fails_WhileAccountIsUnconfirmed()
    {
        var client = factory.CreateClient();
        var email = UniqueEmail("unconfirmed-login");

        var registerResponse = await client.PostAsJsonAsync(
            $"{BaseUrl}/register",
            new RegisterRequest("Grace", "Hopper", email, Password));
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        var loginResponse = await client.PostAsJsonAsync($"{BaseUrl}/login", new LoginRequest(email, Password));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, loginResponse.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(loginResponse);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task ForgotPassword_ThenResetPassword_ThenLoginWithNewPassword_Succeeds()
    {
        var client = factory.CreateClient();
        var emailSender = factory.GetFakeEmailSender();
        var email = UniqueEmail("forgot-reset");
        const string newPassword = "N3wSup3r$ecret!";

        // Register + confirm so the account can actually log in afterwards.
        await client.PostAsJsonAsync($"{BaseUrl}/register", new RegisterRequest("Alan", "Turing", email, Password));
        var confirmationToken = emailSender.LastMessageTo(email)!.ExtractToken();
        await client.PostAsJsonAsync($"{BaseUrl}/confirm-email", new ConfirmEmailRequest(email, confirmationToken));

        // Forgot password.
        var forgotResponse = await client.PostAsJsonAsync($"{BaseUrl}/forgot-password", new ForgotPasswordRequest(email));
        Assert.Equal(HttpStatusCode.OK, forgotResponse.StatusCode);

        var resetEmail = emailSender.LastMessageTo(email);
        Assert.NotNull(resetEmail);
        Assert.Contains("reset-password", resetEmail!.HtmlBody);
        var resetToken = resetEmail.ExtractToken();

        // Reset password with the captured token.
        var resetResponse = await client.PostAsJsonAsync(
            $"{BaseUrl}/reset-password",
            new ResetPasswordRequest(email, resetToken, newPassword));
        Assert.Equal(HttpStatusCode.OK, resetResponse.StatusCode);
        var resetBody = await ReadEnvelopeAsync<object?>(resetResponse);
        Assert.NotNull(resetBody);
        Assert.True(resetBody!.Success);

        // Login with the new password succeeds.
        var loginResponse = await client.PostAsJsonAsync($"{BaseUrl}/login", new LoginRequest(email, newPassword));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var loginBody = await ReadEnvelopeAsync<AuthResponse>(loginResponse);
        Assert.NotNull(loginBody);
        Assert.True(loginBody!.Success);

        // The old password no longer works.
        var oldPasswordLoginResponse = await client.PostAsJsonAsync($"{BaseUrl}/login", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, oldPasswordLoginResponse.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_Fails_WithAStaleOrReusedToken()
    {
        var client = factory.CreateClient();
        var emailSender = factory.GetFakeEmailSender();
        var email = UniqueEmail("stale-reset-token");

        await client.PostAsJsonAsync($"{BaseUrl}/register", new RegisterRequest("Katherine", "Johnson", email, Password));
        var confirmationToken = emailSender.LastMessageTo(email)!.ExtractToken();
        await client.PostAsJsonAsync($"{BaseUrl}/confirm-email", new ConfirmEmailRequest(email, confirmationToken));

        await client.PostAsJsonAsync($"{BaseUrl}/forgot-password", new ForgotPasswordRequest(email));
        var resetToken = emailSender.LastMessageTo(email)!.ExtractToken();

        // First use succeeds and consumes/rotates the security stamp the
        // token was bound to.
        var firstResetResponse = await client.PostAsJsonAsync(
            $"{BaseUrl}/reset-password",
            new ResetPasswordRequest(email, resetToken, "FirstN3wPassword!"));
        Assert.Equal(HttpStatusCode.OK, firstResetResponse.StatusCode);

        // Reusing the very same (now-stale) token must fail.
        var reuseResponse = await client.PostAsJsonAsync(
            $"{BaseUrl}/reset-password",
            new ResetPasswordRequest(email, resetToken, "SecondN3wPassword!"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, reuseResponse.StatusCode);
        var body = await ReadEnvelopeAsync<object?>(reuseResponse);
        Assert.NotNull(body);
        Assert.False(body!.Success);
    }

    [Fact]
    public async Task ResendConfirmation_AndForgotPassword_ReturnTheSameGenericMessage_RegardlessOfWhetherAccountExists()
    {
        // No-user-enumeration guarantee, asserted at the HTTP boundary: both
        // an existing and a non-existent account get identical 200 responses
        // with the same message.
        var client = factory.CreateClient();
        var existingEmail = UniqueEmail("resend-exists");
        await client.PostAsJsonAsync($"{BaseUrl}/register", new RegisterRequest("Existing", "User", existingEmail, Password));

        var resendForExisting = await client.PostAsJsonAsync($"{BaseUrl}/resend-confirmation", new ResendConfirmationRequest(existingEmail));
        var resendForMissing = await client.PostAsJsonAsync($"{BaseUrl}/resend-confirmation", new ResendConfirmationRequest(UniqueEmail("resend-missing")));

        Assert.Equal(HttpStatusCode.OK, resendForExisting.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resendForMissing.StatusCode);
        var existingBody = await ReadEnvelopeAsync<object?>(resendForExisting);
        var missingBody = await ReadEnvelopeAsync<object?>(resendForMissing);
        Assert.Equal(existingBody!.Message, missingBody!.Message);

        var forgotForExisting = await client.PostAsJsonAsync($"{BaseUrl}/forgot-password", new ForgotPasswordRequest(existingEmail));
        var forgotForMissing = await client.PostAsJsonAsync($"{BaseUrl}/forgot-password", new ForgotPasswordRequest(UniqueEmail("forgot-missing")));

        Assert.Equal(HttpStatusCode.OK, forgotForExisting.StatusCode);
        Assert.Equal(HttpStatusCode.OK, forgotForMissing.StatusCode);
        var forgotExistingBody = await ReadEnvelopeAsync<object?>(forgotForExisting);
        var forgotMissingBody = await ReadEnvelopeAsync<object?>(forgotForMissing);
        Assert.Equal(forgotExistingBody!.Message, forgotMissingBody!.Message);
    }

    [Fact]
    public async Task RoleBasedAccess_UserGets403_AdminSucceeds_OnAdminOnlyWrite_AndUnauthenticatedGets401_OnAuthenticatedRead()
    {
        // USER role gets 403 on POST /categories (Admin-only write).
        var userClient = await factory.CreateAuthenticatedClientAsync("User");
        var userResponse = await userClient.PostAsJsonAsync(
            "/api/v1/categories",
            new CategoryRequest($"Should Be Forbidden {Guid.NewGuid():N}"));
        Assert.Equal(HttpStatusCode.Forbidden, userResponse.StatusCode);

        // ADMIN role succeeds on the same endpoint.
        var adminClient = await factory.CreateAuthenticatedClientAsync("Admin");
        var adminResponse = await adminClient.PostAsJsonAsync(
            "/api/v1/categories",
            new CategoryRequest($"Admin Created {Guid.NewGuid():N}"));
        Assert.Equal(HttpStatusCode.Created, adminResponse.StatusCode);

        // Unauthenticated gets 401 on GET /customers (requires authentication).
        var anonymousClient = factory.CreateClient();
        var anonymousResponse = await anonymousClient.GetAsync("/api/v1/customers");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
    }

    [Fact]
    public async Task Register_ReturnsBadRequest_WhenRequestIsInvalid()
    {
        // Controller-style automatic validation (AddFluentValidationAutoValidation()
        // + [ApiController]) is reconfigured via ApiBehaviorOptions.InvalidModelStateResponseFactory
        // in Program.cs to produce the same ApiResponse<object?> envelope
        // (with field-level errors keyed by property name) that
        // ExceptionHandlingMiddleware produces for a manually-thrown
        // FluentValidation.ValidationException, so this asserts that shape
        // rather than the framework's default ValidationProblemDetails.
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            $"{BaseUrl}/register",
            new RegisterRequest(string.Empty, string.Empty, "not-an-email", "short"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await ReadEnvelopeAsync<Dictionary<string, string[]>>(response);
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal("Validation failed", body.Message);
        Assert.NotNull(body.Data);
        Assert.Contains("Email", body.Data!.Keys);
        Assert.Contains("Password", body.Data!.Keys);
    }

    [Fact]
    public async Task Me_ReturnsUnauthorized_WithoutAToken()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync($"{BaseUrl}/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
