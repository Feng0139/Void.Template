namespace Void.Message.Dto.OAuth;

public sealed record OAuthCallbackContext(
    string Code,
    string State,
    string CodeVerifier,
    string RedirectUri);
