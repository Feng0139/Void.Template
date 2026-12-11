namespace Void.Core.Persistence.Entities.OAuthServer;

public sealed class OAuthRefreshToken : IEntity<Guid>
{
    public Guid Id { get; set; }

    public string ClientId { get; set; } = string.Empty;

    public Guid AccountId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public string[] Scopes { get; set; } = [];

    public string? Resource { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}
