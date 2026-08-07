using DotnetWebApiTutorial.Dtos.Auth;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DotnetWebApiTutorial.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<object?>>> Register([FromBody] RegisterRequest request)
    {
        await authService.RegisterAsync(request);

        return Ok(ApiResponse<object?>.Ok(null, "Registration successful. Please check your email to confirm your account."));
    }

    [HttpPost("confirm-email")]
    public async Task<ActionResult<ApiResponse<object?>>> ConfirmEmail([FromBody] ConfirmEmailRequest request)
    {
        await authService.ConfirmEmailAsync(request);

        return Ok(ApiResponse<object?>.Ok(null, "Email confirmed successfully."));
    }

    [HttpPost("resend-confirmation")]
    public async Task<ActionResult<ApiResponse<object?>>> ResendConfirmation([FromBody] ResendConfirmationRequest request)
    {
        await authService.ResendConfirmationAsync(request);

        return Ok(ApiResponse<object?>.Ok(null, "If an account with that email exists and is not yet confirmed, a new confirmation email has been sent."));
    }

    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login([FromBody] LoginRequest request)
    {
        var result = await authService.LoginAsync(request);

        return Ok(ApiResponse<AuthResponse>.Ok(result, "Login successful."));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserProfileResponse>>> Me()
    {
        var result = await authService.GetCurrentUserAsync(User);

        return Ok(ApiResponse<UserProfileResponse>.Ok(result, "Current user retrieved successfully."));
    }

    [HttpPost("forgot-password")]
    public async Task<ActionResult<ApiResponse<object?>>> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        await authService.ForgotPasswordAsync(request);

        return Ok(ApiResponse<object?>.Ok(null, "If an account with that email exists, a password reset email has been sent."));
    }

    [HttpPost("reset-password")]
    public async Task<ActionResult<ApiResponse<object?>>> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        await authService.ResetPasswordAsync(request);

        return Ok(ApiResponse<object?>.Ok(null, "Password reset successfully."));
    }
}
