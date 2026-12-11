namespace Void.Message.Dto.OAuth;

public sealed record OAuthAuthorizationContext(
    string State,
    string CodeChallenge,
    string RedirectUri);
