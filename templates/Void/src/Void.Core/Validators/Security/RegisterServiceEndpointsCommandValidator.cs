using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Security;

namespace Void.Core.Validators.Security;

public sealed class RegisterServiceEndpointsCommandValidator : AbstractValidator<RegisterServiceEndpointsCommand>
{
    public RegisterServiceEndpointsCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.ServiceName)
            .NotEmpty()
            .WithLocalizedMessage(localizer, "RbacServiceName.Required");

        RuleFor(command => command.Endpoints)
            .Must(items => items.All(item => !string.IsNullOrWhiteSpace(item.Endpoint) && !string.IsNullOrWhiteSpace(item.Method)))
            .WithLocalizedMessage(localizer, "RbacEndpoint.Invalid");
    }
}
