using DotnetWebApiTutorial.Dtos.Product;
using FluentValidation;

namespace DotnetWebApiTutorial.Validators;

public class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    public ProductRequestValidator()
    {
        RuleFor(x => x.CategoryId)
            .GreaterThan(0);

        RuleFor(x => x.ProductName)
            .NotEmpty()
            .MaximumLength(255);

        RuleFor(x => x.UnitPrice)
            .GreaterThan(0);
    }
}
