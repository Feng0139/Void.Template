using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Enum.OAuthServer;

namespace Void.Core.Validators.OAuthServer;

public sealed class CreateOAuthClientCommandValidator : AbstractValidator<CreateOAuthClientCommand>
{
    public CreateOAuthClientCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Name)
            .NotEmpty().WithLocalizedMessage(localizer, "OAuthClientName.Required")
            .MaximumLength(100).WithLocalizedMessage(localizer, "OAuthClientName.MaxLength");

        RuleFor(command => command.ClientType)
            .IsInEnum().WithLocalizedMessage(localizer, "OAuthClientType.Invalid");

        RuleFor(command => command.AllowedGrantTypes)
            .NotEmpty().WithLocalizedMessage(localizer, "OAuthGrantTypes.Required")
            .Must(grants => grants.All(grant => OAuthServerConstants.GrantTypes.All.Contains(grant, StringComparer.Ordinal)))
            .WithLocalizedMessage(localizer, "OAuthGrantTypes.Invalid")
            .Must((command, grants) => command.ClientType != OAuthClientType.Public
                                       || !grants.Contains(OAuthServerConstants.GrantTypes.ClientCredentials, StringComparer.Ordinal))
            .WithLocalizedMessage(localizer, "OAuthGrantTypes.PublicClientCredentialsNotAllowed");

        RuleFor(command => command.AllowedScopes)
            .NotEmpty().WithLocalizedMessage(localizer, "OAuthScopes.Required")
            .Must(scopes => scopes.All(IsValidScope))
            .WithLocalizedMessage(localizer, "OAuthScopes.Invalid");

        RuleFor(command => command.RedirectUris)
            .NotEmpty()
            .When(command => command.AllowedGrantTypes.Contains(
                OAuthServerConstants.GrantTypes.AuthorizationCode, StringComparer.Ordinal))
            .WithLocalizedMessage(localizer, "OAuthRedirectUris.Required")
            .Must(uris => uris.All(IsValidRedirectUri))
            .WithLocalizedMessage(localizer, "OAuthRedirectUris.Invalid");
    }

    internal static bool IsValidScope(string scope)
    {
        return !string.IsNullOrWhiteSpace(scope) && !scope.Trim().Any(char.IsWhiteSpace);
    }

    internal static bool IsValidRedirectUri(string uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
            return false;

        if (!Uri.TryCreate(uri.Trim(), UriKind.Absolute, out var parsed))
            return false;

        return (parsed.Scheme == Uri.UriSchemeHttps || parsed.Scheme == Uri.UriSchemeHttp)
               && string.IsNullOrEmpty(parsed.Fragment);
    }
}
