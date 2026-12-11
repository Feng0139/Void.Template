namespace Void.Core.Persistence.Entities;

public interface IEntity
{
}

public interface IEntity<TKey> : IEntity
{
    TKey Id { get; set; }
}

public interface IEntityCreated : IEntity
{
    DateTimeOffset CreatedAt { get; set; }
}

public interface IEntityModified : IEntity
{
    DateTimeOffset? UpdatedAt { get; set; }
}

public interface IEntityAudit : IEntityCreated, IEntityModified
{
    Guid? CreatedBy { get; set; }

    Guid? LastModifiedBy { get; set; }
}

public interface IEntityAudit<TKey> : IEntity<TKey>, IEntityAudit
{
}