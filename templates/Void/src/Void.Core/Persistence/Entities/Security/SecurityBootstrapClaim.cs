namespace Void.Core.Persistence.Entities.Security;

public sealed class SecurityBootstrapClaim : IEntity<string>
{
    public string Id { get; set; } = string.Empty;

    public Guid AccountId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
