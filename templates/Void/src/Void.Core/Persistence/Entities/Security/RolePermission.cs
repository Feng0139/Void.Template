namespace Void.Core.Persistence.Entities.Security;

public sealed class RolePermission : IEntityAudit<Guid>
{
    public Guid Id { get; set; }

    public Guid RoleId { get; set; }

    public Guid PermissionId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}
