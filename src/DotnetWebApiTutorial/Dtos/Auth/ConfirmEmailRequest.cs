namespace DotnetWebApiTutorial.Dtos.Auth;

public record ConfirmEmailRequest(string Email, string Token);
