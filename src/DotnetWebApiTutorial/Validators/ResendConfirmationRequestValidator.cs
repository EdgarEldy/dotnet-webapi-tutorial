using DotnetWebApiTutorial.Dtos.Auth;
using FluentValidation;

namespace DotnetWebApiTutorial.Validators;

public class ResendConfirmationRequestValidator : AbstractValidator<ResendConfirmationRequest>
{
    public ResendConfirmationRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(255);
    }
}
