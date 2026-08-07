using DotnetWebApiTutorial.Dtos.Category;
using FluentValidation;

namespace DotnetWebApiTutorial.Validators;

public class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator()
    {
        RuleFor(x => x.CategoryName)
            .NotEmpty()
            .MaximumLength(255);
    }
}
