using Void.Message.Enum.Account;

namespace Void.Core.Persistence.Entities.Account;

public sealed class UserAccount : IEntityAudit<Guid>
{
    public Guid Id { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string? Email { get; set; }

    public string PasswordHash { get; set; } = string.Empty;

    public AccountStatus Status { get; set; } = AccountStatus.Active;

    public DateTimeOffset? EmailVerifiedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}