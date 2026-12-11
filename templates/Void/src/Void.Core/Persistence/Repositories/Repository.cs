using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Void.Core.Persistence.Db;
using Void.Core.Persistence.Entities;

namespace Void.Core.Persistence.Repositories;

public sealed class Repository<TEntity>(VoidDbContext dbContext) : IRepository<TEntity> where TEntity : class, IEntity
{
    public async Task<TEntity?> GetByIdAsync<TKey>(TKey id, CancellationToken cancellationToken = default)
    {
        return await dbContext.Set<TEntity>().FindAsync([id], cancellationToken).ConfigureAwait(false);
    }

    public async Task<TEntity?> SingleOrDefaultAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default)
    {
        return await dbContext.Set<TEntity>().SingleOrDefaultAsync(predicate, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TEntity?> FirstOrDefaultAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default)
    {
        return await dbContext.Set<TEntity>().FirstOrDefaultAsync(predicate, cancellationToken).ConfigureAwait(false);
    }

    public async Task<List<TEntity>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Set<TEntity>().ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<List<TEntity>> ToListAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default)
    {
        return await dbContext.Set<TEntity>().Where(predicate).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task InsertAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        await dbContext.AddAsync(entity, cancellationToken).ConfigureAwait(false);
    }

    public async Task InsertManyAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default)
    {
        await dbContext.AddRangeAsync(entities, cancellationToken).ConfigureAwait(false);
    }

    public Task UpdateAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        dbContext.Update(entity);
        return Task.CompletedTask;
    }

    public Task UpdateManyAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default)
    {
        dbContext.UpdateRange(entities);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        dbContext.Remove(entity);
        return Task.CompletedTask;
    }

    public Task DeleteManyAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default)
    {
        dbContext.RemoveRange(entities);
        return Task.CompletedTask;
    }

    public async Task DeleteAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default)
    {
        var entities = await dbContext.Set<TEntity>().Where(predicate).ToListAsync(cancellationToken).ConfigureAwait(false);

        if (entities.Count > 0)
            dbContext.RemoveRange(entities);
    }

    public async Task<int> CountAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default)
    {
        return await dbContext.Set<TEntity>().CountAsync(predicate, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default)
    {
        return await dbContext.Set<TEntity>().AnyAsync(predicate, cancellationToken).ConfigureAwait(false);
    }

    public Task<List<TEntity>> SqlQueryAsync(string sql, params object[] parameters)
    {
        return SqlQueryAsync(sql, CancellationToken.None, parameters);
    }

    public async Task<List<TEntity>> SqlQueryAsync(string sql, CancellationToken cancellationToken, params object[] parameters)
    {
        return await dbContext.Set<TEntity>().FromSqlRaw(sql, parameters).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public IQueryable<TEntity> Query(Expression<Func<TEntity, bool>>? predicate = null)
    {
        return predicate is null ? dbContext.Set<TEntity>() : dbContext.Set<TEntity>().Where(predicate);
    }

    public IQueryable<TEntity> QueryNoTracking(Expression<Func<TEntity, bool>>? predicate = null)
    {
        return predicate is null
            ? dbContext.Set<TEntity>().AsNoTracking()
            : dbContext.Set<TEntity>().AsNoTracking().Where(predicate);
    }
}