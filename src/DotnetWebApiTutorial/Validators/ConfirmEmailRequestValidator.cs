using DotnetWebApiTutorial.Dtos.Auth;
using FluentValidation;

namespace DotnetWebApiTutorial.Validators;

public class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(255);

        RuleFor(x => x.Token)
            .NotEmpty();
    }
}
