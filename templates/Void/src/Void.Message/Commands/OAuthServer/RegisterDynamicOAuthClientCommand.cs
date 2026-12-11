using Mediator;
using Void.Message.Dto.OAuthServer;

namespace Void.Message.Commands.OAuthServer;

public sealed record RegisterDynamicOAuthClientCommand(
    string? ClientName,
    IReadOnlyList<string>? RedirectUris,
    IReadOnlyList<string>? GrantTypes,
    IReadOnlyList<string>? ResponseTypes,
    string? TokenEndpointAuthMethod,
    string? Scope,
    string? ClientUri = null,
    string? LogoUri = null)
    : ICommand<OAuthClientRegistrationResponse>;
