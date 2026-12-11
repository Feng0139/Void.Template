namespace Void.Core.Persistence.Entities.Security;

public sealed class SystemApiKeyRole : IEntityAudit<Guid>
{
    public Guid Id { get; set; }

    public Guid SystemApiKeyId { get; set; }

    public Guid RoleId { get; set; }

    public DateTimeOffset? Deadline { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}
