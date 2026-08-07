using DotnetWebApiTutorial.Dtos.Customer;
using FluentValidation;

namespace DotnetWebApiTutorial.Validators;

public class CustomerRequestValidator : AbstractValidator<CustomerRequest>
{
    public CustomerRequestValidator()
    {
        RuleFor(x => x.FirstName)
            .NotEmpty()
            .MaximumLength(255);

        RuleFor(x => x.LastName)
            .NotEmpty()
            .MaximumLength(255);

        RuleFor(x => x.Telephone)
            .NotEmpty()
            .MaximumLength(50);

        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(255);

        RuleFor(x => x.Address)
            .NotEmpty()
            .MaximumLength(255);
    }
}
