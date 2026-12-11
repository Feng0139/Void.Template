using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;

namespace Void.Core.Validators.OAuthServer;

public sealed class UpdateOAuthClientCommandValidator : AbstractValidator<UpdateOAuthClientCommand>
{
    public UpdateOAuthClientCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Name)
            .NotEmpty().WithLocalizedMessage(localizer, "OAuthClientName.Required")
            .MaximumLength(100).WithLocalizedMessage(localizer, "OAuthClientName.MaxLength");

        RuleFor(command => command.AllowedGrantTypes)
            .NotEmpty().WithLocalizedMessage(localizer, "OAuthGrantTypes.Required")
            .Must(grants => grants.All(grant => OAuthServerConstants.GrantTypes.All.Contains(grant, StringComparer.Ordinal)))
            .WithLocalizedMessage(localizer, "OAuthGrantTypes.Invalid");

        RuleFor(command => command.AllowedScopes)
            .NotEmpty().WithLocalizedMessage(localizer, "OAuthScopes.Required")
            .Must(scopes => scopes.All(CreateOAuthClientCommandValidator.IsValidScope))
            .WithLocalizedMessage(localizer, "OAuthScopes.Invalid");

        RuleFor(command => command.RedirectUris)
            .NotEmpty()
            .When(command => command.AllowedGrantTypes.Contains(
                OAuthServerConstants.GrantTypes.AuthorizationCode, StringComparer.Ordinal))
            .WithLocalizedMessage(localizer, "OAuthRedirectUris.Required")
            .Must(uris => uris.All(CreateOAuthClientCommandValidator.IsValidRedirectUri))
            .WithLocalizedMessage(localizer, "OAuthRedirectUris.Invalid");
    }
}
