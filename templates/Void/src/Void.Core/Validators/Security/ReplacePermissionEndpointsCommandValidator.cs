using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Security;

namespace Void.Core.Validators.Security;

public sealed class ReplacePermissionEndpointsCommandValidator : AbstractValidator<ReplacePermissionEndpointsCommand>
{
    public ReplacePermissionEndpointsCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Endpoints)
            .Must(items => items.All(item => !string.IsNullOrWhiteSpace(item.Endpoint) && !string.IsNullOrWhiteSpace(item.Method)))
            .WithLocalizedMessage(localizer, "RbacEndpoint.Invalid");
    }
}
