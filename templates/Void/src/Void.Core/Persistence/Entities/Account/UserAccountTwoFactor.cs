using System.ComponentModel.DataAnnotations;

namespace Void.Core.Persistence.Entities.Account;

public sealed class UserAccountTwoFactor : IEntityAudit
{
    [Key]
    public Guid AccountId { get; set; }

    /// <summary>Encrypted Base32 TOTP secret protected via ISecretEncryptor.</summary>
    public string Secret { get; set; } = string.Empty;

    public DateTimeOffset SetupAt { get; set; }

    public DateTimeOffset? EnabledAt { get; set; }

    /// <summary>Last accepted TOTP 30-second time step for replay prevention.</summary>
    public long? LastUsedTimeStep { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}
