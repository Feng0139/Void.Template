namespace Void.Core.Persistence.Entities.Account;

public sealed class UserAccountTwoFactorRecoveryCode : IEntity<Guid>
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public string CodeHash { get; set; } = string.Empty;

    public DateTimeOffset? UsedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
