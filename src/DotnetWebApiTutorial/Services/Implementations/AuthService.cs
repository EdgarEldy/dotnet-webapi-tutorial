using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DotnetWebApiTutorial.Dtos.Auth;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Models.Identity;
using DotnetWebApiTutorial.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace DotnetWebApiTutorial.Services.Implementations;

public class AuthService(
    UserManager<AppUser> userManager,
    IEmailSender emailSender,
    IConfiguration configuration) : IAuthService
{
    private const string DefaultRole = "User";

    public async Task RegisterAsync(RegisterRequest request)
    {
        var existing = await userManager.FindByEmailAsync(request.Email);

        if (existing is not null)
        {
            throw new BusinessRuleException($"Email '{request.Email}' is already registered.");
        }

        var user = new AppUser
        {
            UserName = request.Email,
            Email = request.Email,
            FirstName = request.FirstName,
            LastName = request.LastName
        };

        // Created unconfirmed (EmailConfirmed defaults to false) — the
        // RequireConfirmedEmail sign-in setting only blocks LoginAsync, not
        // account creation, so the user row exists immediately.
        var result = await userManager.CreateAsync(user, request.Password);

        if (!result.Succeeded)
        {
            throw new BusinessRuleException(DescribeErrors(result));
        }

        await userManager.AddToRoleAsync(user, DefaultRole);

        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = BuildLink("confirm-email", user.Email!, token);

        await emailSender.SendAsync(
            user.Email!,
            "Confirm your email",
            $"<p>Welcome! Please confirm your account by clicking <a href=\"{link}\">this link</a>.</p>");
    }

    public async Task ConfirmEmailAsync(ConfirmEmailRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email)
            ?? throw new ResourceNotFoundException($"No account found for email '{request.Email}'.");

        var result = await userManager.ConfirmEmailAsync(user, request.Token);

        if (!result.Succeeded)
        {
            throw new BusinessRuleException("Email confirmation failed. The link may be invalid or expired.");
        }
    }

    public async Task ResendConfirmationAsync(ResendConfirmationRequest request)
    {
        // Deliberately no-op (same return either way) when the account
        // doesn't exist or is already confirmed, so this endpoint can't be
        // used to probe which emails have an account.
        var user = await userManager.FindByEmailAsync(request.Email);

        if (user is null || user.EmailConfirmed)
        {
            return;
        }

        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = BuildLink("confirm-email", user.Email!, token);

        await emailSender.SendAsync(
            user.Email!,
            "Confirm your email",
            $"<p>Please confirm your account by clicking <a href=\"{link}\">this link</a>.</p>");
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email)
            ?? throw new BusinessRuleException("Invalid email or password.");

        // Ordering matters: reject unconfirmed accounts before ever checking
        // the password, so a wrong password on an unconfirmed account still
        // surfaces the "confirm your email" message rather than a generic
        // credentials failure.
        if (!user.EmailConfirmed)
        {
            throw new BusinessRuleException("Please confirm your email address before logging in.");
        }

        var passwordValid = await userManager.CheckPasswordAsync(user, request.Password);

        if (!passwordValid)
        {
            throw new BusinessRuleException("Invalid email or password.");
        }

        var roles = await userManager.GetRolesAsync(user);

        return BuildAuthResponse(user, roles);
    }

    public async Task<UserProfileResponse> GetCurrentUserAsync(ClaimsPrincipal principal)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new BusinessRuleException("Unable to determine the current user.");

        var user = await userManager.FindByIdAsync(userId)
            ?? throw new ResourceNotFoundException("The current user could not be found.");

        var roles = await userManager.GetRolesAsync(user);

        return new UserProfileResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.FirstName,
            user.LastName,
            user.EmailConfirmed,
            roles);
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        // Always returns the same generic outcome regardless of whether the
        // account exists — no user enumeration.
        var user = await userManager.FindByEmailAsync(request.Email);

        if (user is null)
        {
            return;
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = BuildLink("reset-password", user.Email!, token);

        await emailSender.SendAsync(
            user.Email!,
            "Reset your password",
            $"<p>Reset your password by clicking <a href=\"{link}\">this link</a>. If you didn't request this, you can ignore this email.</p>");
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email)
            ?? throw new BusinessRuleException("Unable to reset the password with the supplied information.");

        var result = await userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);

        if (!result.Succeeded)
        {
            throw new BusinessRuleException(DescribeErrors(result));
        }
    }

    private AuthResponse BuildAuthResponse(AppUser user, IList<string> roles)
    {
        var jwtSection = configuration.GetSection("Jwt");
        var key = jwtSection["Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var issuer = jwtSection["Issuer"];
        var audience = jwtSection["Audience"];
        var expiryMinutes = int.TryParse(jwtSection["ExpiryMinutes"], out var minutes) ? minutes : 60;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var expiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: signingCredentials);

        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        return new AuthResponse(tokenString, expiresAt, user.Email ?? string.Empty, roles);
    }

    // Confirmation/reset links point at the frontend, which is expected to
    // read the `email`/`token` query params and call back into
    // POST /confirm-email or POST /reset-password with them.
    private string BuildLink(string frontendPath, string email, string token)
    {
        var frontendUrl = configuration["AppUrl:Frontend"]
            ?? throw new InvalidOperationException("AppUrl:Frontend is not configured.");

        var encodedEmail = Uri.EscapeDataString(email);
        var encodedToken = Uri.EscapeDataString(token);

        return $"{frontendUrl.TrimEnd('/')}/{frontendPath}?email={encodedEmail}&token={encodedToken}";
    }

    private static string DescribeErrors(IdentityResult result) =>
        string.Join(" ", result.Errors.Select(e => e.Description));
}
