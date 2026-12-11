using Mediator;

namespace Void.Message.Commands.OAuthServer;

public sealed record OAuthInitiateAuthorizeCommand(
    string? ClientId,
    string? RedirectUri,
    string? ResponseType,
    string? Scope,
    string? State,
    string? CodeChallenge,
    string? CodeChallengeMethod,
    string? Nonce,
    string? Resource = null)
    : IQuery<string>;
