using Microsoft.AspNetCore.Identity;

namespace DotnetWebApiTutorial.Models.Identity;

public class AppUser : IdentityUser
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
}
