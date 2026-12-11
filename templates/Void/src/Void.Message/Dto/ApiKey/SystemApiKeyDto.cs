namespace Void.Message.Dto.ApiKey;

public sealed record SystemApiKeyDto(
    Guid Id,
    string Name,
    string? KeyHint,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? RevokedAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset CreatedAt);
