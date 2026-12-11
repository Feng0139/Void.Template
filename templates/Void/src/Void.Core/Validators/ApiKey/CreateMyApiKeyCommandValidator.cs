using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.ApiKey;

namespace Void.Core.Validators.ApiKey;

public sealed class CreateMyApiKeyCommandValidator : AbstractValidator<CreateMyApiKeyCommand>
{
    public CreateMyApiKeyCommandValidator(
        TimeProvider timeProvider,
        IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Name)
            .MaximumLength(100)
            .When(command => !string.IsNullOrEmpty(command.Name))
            .WithLocalizedMessage(localizer, "ApiKeyName.MaxLength");

        RuleFor(command => command.ExpiresAt)
            .Must(expiresAt => !expiresAt.HasValue || expiresAt.Value > timeProvider.GetUtcNow())
            .WithLocalizedMessage(localizer, "ApiKeyExpiresAt.MustBeFuture");
    }
}
