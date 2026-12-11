using Mediator;

namespace Void.Message.Commands.OAuthServer;

public sealed record OAuthTokenRevokeCommand(
    string? ClientId,
    string? ClientSecret,
    string? Token,
    string? AuthorizationHeader = null)
    : ICommand<Unit>;
