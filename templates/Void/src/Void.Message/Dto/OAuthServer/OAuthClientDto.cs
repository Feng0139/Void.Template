using Void.Message.Enum.OAuthServer;

namespace Void.Message.Dto.OAuthServer;

public sealed record OAuthClientDto(
    Guid Id,
    string ClientId,
    string Name,
    string? Description,
    OAuthClientType ClientType,
    IReadOnlyList<string> RedirectUris,
    IReadOnlyList<string> AllowedGrantTypes,
    IReadOnlyList<string> AllowedScopes,
    bool RequirePkce,
    bool RequireConsent,
    bool IsActive,
    DateTimeOffset CreatedAt,
    Guid? CreatedBy);
