namespace Void.Core.Persistence.Entities.OAuthServer;

public sealed class OAuthUserConsent : IEntityAudit<Guid>
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public string ClientId { get; set; } = string.Empty;

    public string[] Scopes { get; set; } = [];

    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}
