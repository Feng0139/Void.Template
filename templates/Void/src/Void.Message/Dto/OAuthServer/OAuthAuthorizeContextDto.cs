namespace Void.Message.Dto.OAuthServer;

public sealed record OAuthAuthorizeContextDto(
    string RequestId,
    string ClientId,
    string ClientName,
    string? ClientDescription,
    IReadOnlyList<string> Scopes,
    bool CanAutoApprove,
    bool IsDynamicClient = false,
    string? RedirectUri = null);
