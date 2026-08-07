using DotnetWebApiTutorial.Dtos.Auth;
using FluentValidation;

namespace DotnetWebApiTutorial.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FirstName)
            .NotEmpty()
            .MaximumLength(255);

        RuleFor(x => x.LastName)
            .NotEmpty()
            .MaximumLength(255);

        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(255);

        // Kept intentionally light — ASP.NET Core Identity's own default
        // password options (digit/upper/lower/non-alphanumeric, min length)
        // already enforce complexity server-side via UserManager.CreateAsync;
        // this just rejects obviously-too-short input before hitting Identity.
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8);
    }
}
