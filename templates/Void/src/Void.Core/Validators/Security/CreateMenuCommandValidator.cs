using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Security;

namespace Void.Core.Validators.Security;

public sealed class CreateMenuCommandValidator : AbstractValidator<CreateMenuCommand>
{
    public CreateMenuCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Name)
            .NotEmpty().WithLocalizedMessage(localizer, "RbacName.Required")
            .MaximumLength(100).WithLocalizedMessage(localizer, "RbacName.MaxLength");

        RuleFor(command => command.Type)
            .IsInEnum().WithLocalizedMessage(localizer, "RbacType.Invalid");

        RuleFor(command => command.Status)
            .IsInEnum().WithLocalizedMessage(localizer, "RbacStatus.Invalid");
    }
}
