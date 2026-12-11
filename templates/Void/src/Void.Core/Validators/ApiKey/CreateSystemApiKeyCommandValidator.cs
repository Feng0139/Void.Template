using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.ApiKey;

namespace Void.Core.Validators.ApiKey;

public sealed class CreateSystemApiKeyCommandValidator : AbstractValidator<CreateSystemApiKeyCommand>
{
    public CreateSystemApiKeyCommandValidator(
        TimeProvider timeProvider,
        IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Name)
            .NotEmpty().WithLocalizedMessage(localizer, "ApiKeyName.Required")
            .MaximumLength(100).WithLocalizedMessage(localizer, "ApiKeyName.MaxLength");

        RuleFor(command => command.ExpiresAt)
            .Must(expiresAt => !expiresAt.HasValue || expiresAt.Value > timeProvider.GetUtcNow())
            .WithLocalizedMessage(localizer, "ApiKeyExpiresAt.MustBeFuture");
    }
}
