using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Void.Core.Persistence.Entities;
using Void.Core.Services.Identity;

namespace Void.Core.Persistence.Db;

public class VoidDbContext(
    DbContextOptions<VoidDbContext> options,
    ICurrentUser? currentUser = null,
    TimeProvider? timeProvider = null) : DbContext(options), IUnitOfWork
{
    public bool HasActiveTransaction => Database.CurrentTransaction is not null;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VoidDbContext).Assembly);

        var entityTypes = typeof(VoidDbContext).Assembly
            .GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false }
                           && typeof(IEntity).IsAssignableFrom(type)
                           && modelBuilder.Model.FindEntityType(type) is null);

        foreach (var entityType in entityTypes)
            modelBuilder.Entity(entityType);

        base.OnModelCreating(modelBuilder);
    }

    public override int SaveChanges()
    {
        ApplyAuditFields();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        ApplyAuditFields();
        return base.SaveChangesAsync(cancellationToken);
    }

    public async Task<IDbContextTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default)
    {
        return await Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IDbContextTransaction> BeginTransactionAsync(
        IsolationLevel isolationLevel,
        CancellationToken cancellationToken = default)
    {
        return await Database.BeginTransactionAsync(isolationLevel, cancellationToken).ConfigureAwait(false);
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        var transaction = Database.CurrentTransaction;
        if (transaction is null)
            return;

        try
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await transaction.DisposeAsync().ConfigureAwait(false);
        }
    }

    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        var transaction = Database.CurrentTransaction;
        if (transaction is null)
            return;

        try
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await transaction.DisposeAsync().ConfigureAwait(false);
        }
    }

    private void ApplyAuditFields()
    {
        var now = (timeProvider ?? TimeProvider.System).GetUtcNow();
        var actorId = currentUser?.Id;

        foreach (var entry in ChangeTracker
                     .Entries()
                     .Where(entry => entry.Entity is IEntityAudit))
        {
            var entity = (IEntityAudit)entry.Entity;

            switch (entry.State)
            {
                case EntityState.Added:
                    if (entity.CreatedAt == default)
                        entity.CreatedAt = now;

                    entity.CreatedBy ??= actorId;
                    entity.UpdatedAt ??= now;
                    entity.LastModifiedBy ??= actorId;
                    break;

                case EntityState.Modified:
                    entity.UpdatedAt = now;
                    entity.LastModifiedBy = actorId ?? entity.LastModifiedBy;
                    break;
            }
        }
    }
}