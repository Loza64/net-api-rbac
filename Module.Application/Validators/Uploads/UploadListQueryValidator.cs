using FluentValidation;
using Module.Application.Contracts.Uploads;

namespace Module.Application.Validators.Uploads;

public class UploadListQueryValidator : AbstractValidator<UploadListQuery>
{
    public UploadListQueryValidator()
    {
        RuleFor(x => x.Page).Page();
        RuleFor(x => x.PageSize).PageSize();
    }
}
