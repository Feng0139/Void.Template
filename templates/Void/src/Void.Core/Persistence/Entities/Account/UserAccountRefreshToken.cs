namespace Void.Core.Persistence.Entities.Account;

public sealed class UserAccountRefreshToken : IEntity<Guid>
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
//#if (EnableTwoFactorCenter)

    public bool IsTwoFactorAuthenticated { get; set; }
//#endif
}