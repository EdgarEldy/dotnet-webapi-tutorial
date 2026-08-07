namespace DotnetWebApiTutorial.Dtos.Auth;

public record ResetPasswordRequest(string Email, string Token, string NewPassword);
