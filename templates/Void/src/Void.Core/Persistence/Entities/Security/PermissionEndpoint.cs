namespace Void.Core.Persistence.Entities.Security;

public sealed class PermissionEndpoint : IEntityAudit<Guid>
{
    public Guid Id { get; set; }

    public Guid PermissionId { get; set; }

    public string ServiceName { get; set; } = string.Empty;

    public string Endpoint { get; set; } = string.Empty;

    public string Method { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? LastModifiedBy { get; set; }
}
