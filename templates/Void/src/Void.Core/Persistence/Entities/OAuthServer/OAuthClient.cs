using Void.Message.Enum.OAuthServer;

namespace Void.Core.Persistence.Entities.OAuthServer;

public sealed class OAuthClient : IEntityAudit<Guid>
{
    public Guid Id { get; set; }

    public string ClientId { get; set; } = string.Empty;

    public string? ClientSecretHash { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public OAuthClientType ClientType { get; set; } = OAuthClientType.Confidential;

    public string[] RedirectUris { get; set; } = [];

    public string[] AllowedGrantTypes { get; set; } = [];

    public string[] AllowedScopes { get; set; } = [];

    public bool RequirePkce { get; set; } = true;

    public bool RequireConsent { get; set; } = true;

    public bool IsActive { get; set; } = true;

    public bool IsDynamic { get; set; }

    public DateTimeOffset? LastUsedAt { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}
