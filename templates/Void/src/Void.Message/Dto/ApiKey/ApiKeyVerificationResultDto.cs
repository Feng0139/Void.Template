using Void.Message.Enum.ApiKey;

namespace Void.Message.Dto.ApiKey;

public sealed record ApiKeyVerificationResultDto(
    bool IsValid,
    ApiKeyKind? Kind,
    Guid? KeyId,
    Guid? AccountId,
    string? Name,
    DateTimeOffset? ExpiresAt)
{
    public static ApiKeyVerificationResultDto Invalid { get; } = new(false, null, null, null, null, null);
}
