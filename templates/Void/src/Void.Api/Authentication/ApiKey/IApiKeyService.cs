using Void.Message.Enum.ApiKey;

namespace Void.Api.Authentication.ApiKey;

/// <summary>
/// Describes the identity resolved from a valid API key.
/// <paramref name="KeyId"/> is the row id of the API key record (used to update LastUsedAt).
/// </summary>
public sealed record ApiKeyIdentity(ApiKeyKind Kind, Guid KeyId, Guid? AccountId, string Name);

public interface IApiKeyService
{
    /// <summary>
    /// Resolves a raw API key to an identity (system or user). Returns <c>null</c>
    /// when the key is unknown, revoked or expired.
    /// </summary>
    Task<ApiKeyIdentity?> ResolveAsync(string apiKey, CancellationToken cancellationToken);
}
