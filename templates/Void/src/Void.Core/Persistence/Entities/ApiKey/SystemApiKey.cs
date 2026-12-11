namespace Void.Core.Persistence.Entities.ApiKey;

/// <summary>
/// A system (service-to-service / machine) API key. Managed centrally, can be revoked.
/// The raw key is never stored; only its hash is persisted.
/// </summary>
public sealed class SystemApiKey : IEntityAudit<Guid>
{
    public Guid Id { get; set; }

    /// <summary>Human-readable name of the consumer (e.g. "billing-service").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Hash of the API key value.</summary>
    public string KeyHash { get; set; } = string.Empty;

    /// <summary>Non-secret masked key preview (e.g. sk_aB3d••••9xYz) for display and identification.</summary>
    public string? KeyHint { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public DateTimeOffset? LastUsedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}
