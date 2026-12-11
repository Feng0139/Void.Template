using Mediator;
using Void.Message.Dto.OAuthServer;

namespace Void.Message.Commands.OAuthServer;

public sealed record OAuthTokenExchangeCommand(
    string? GrantType,
    string? ClientId,
    string? ClientSecret,
    string? Code,
    string? RedirectUri,
    string? CodeVerifier,
    string? RefreshToken,
    string? Scope,
    string? AuthorizationHeader = null,
    string? Resource = null)
    : ICommand<OAuthTokenResponse>;
