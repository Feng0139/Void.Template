namespace Void.Core.Persistence.Entities.Account;

public sealed class UserAccountOAuthBinding : IEntityAudit<Guid>
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string ProviderUserId { get; set; } = string.Empty;

    public string? DisplayName { get; set; }

    public string? Email { get; set; }

    /// <summary>Encrypted provider access token protected via ISecretEncryptor.</summary>
    public string? AccessToken { get; set; }

    public DateTimeOffset? AccessTokenExpiresAt { get; set; }

    /// <summary>Encrypted provider refresh token protected via ISecretEncryptor.</summary>
    public string? RefreshToken { get; set; }

    public DateTimeOffset? RefreshTokenExpiresAt { get; set; }

    public string? Scope { get; set; }

    public string? ExtraData { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}