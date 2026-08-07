namespace DotnetWebApiTutorial.Dtos.Auth;

public record AuthResponse(string Token, DateTime ExpiresAt, string Email, IEnumerable<string> Roles);
