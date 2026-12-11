namespace Void.Core.Persistence.Entities.ApiKey;

/// <summary>
/// An API key owned by a user account. Authenticating with it yields that user's identity.
/// The raw key is never stored; only its hash is persisted.
/// </summary>
public sealed class UserAccountApiKey : IEntityAudit<Guid>
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    /// <summary>Optional friendly label for the key.</summary>
    public string? Name { get; set; }

    /// <summary>Hash of the API key value.</summary>
    public string KeyHash { get; set; } = string.Empty;

    /// <summary>Non-secret masked key preview (e.g. uk_aB3d••••9xYz) for display and identification.</summary>
    public string? KeyHint { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public DateTimeOffset? LastUsedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}
