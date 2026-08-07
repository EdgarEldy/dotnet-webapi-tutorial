namespace DotnetWebApiTutorial.Dtos.Auth;

public record UserProfileResponse(
    string Id,
    string Email,
    string FirstName,
    string LastName,
    bool EmailConfirmed,
    IEnumerable<string> Roles);
