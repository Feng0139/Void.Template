using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.ApiKey;

namespace Void.Core.Validators.ApiKey;

public sealed class RevokeSystemApiKeyCommandValidator : AbstractValidator<RevokeSystemApiKeyCommand>
{
    public RevokeSystemApiKeyCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Id).NotEmpty().WithLocalizedMessage(localizer, "ApiKeyId.Required");
    }
}
