using Void.Message.Enum.Security;

namespace Void.Core.Persistence.Entities.Security;

public sealed class Permission : IEntityAudit<Guid>
{
    public Guid Id { get; set; }

    public Guid ParentId { get; set; }

    public PermissionType Type { get; set; } = PermissionType.Action;

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int Sequence { get; set; }

    public SecurityStatus Status { get; set; } = SecurityStatus.Enabled;

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}
