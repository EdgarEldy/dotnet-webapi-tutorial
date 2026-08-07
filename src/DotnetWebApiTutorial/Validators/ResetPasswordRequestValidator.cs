using DotnetWebApiTutorial.Dtos.Auth;
using FluentValidation;

namespace DotnetWebApiTutorial.Validators;

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(255);

        RuleFor(x => x.Token)
            .NotEmpty();

        // Kept intentionally light — ASP.NET Core Identity's own default
        // password options already enforce complexity server-side via
        // UserManager.ResetPasswordAsync.
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8);
    }
}
