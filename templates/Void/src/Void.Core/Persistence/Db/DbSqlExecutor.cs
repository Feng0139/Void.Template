using Microsoft.EntityFrameworkCore;
using Void.Core.DependencyInjection;

namespace Void.Core.Persistence.Db;

public interface IDbSqlExecutor
{
    Task<int> ExecuteSqlAsync(FormattableString sql, CancellationToken cancellationToken = default);

    Task<int> ExecuteSqlAsync(string sql, IEnumerable<object> parameters, CancellationToken cancellationToken = default);

    Task<List<TResult>> SqlQueryAsync<TResult>(FormattableString sql, CancellationToken cancellationToken = default);

    Task<List<TResult>> SqlQueryAsync<TResult>(string sql, IEnumerable<object> parameters, CancellationToken cancellationToken = default);
}

public sealed class DbSqlExecutor(VoidDbContext dbContext) : IDbSqlExecutor, IScopedDependency
{
    public Task<int> ExecuteSqlAsync(FormattableString sql, CancellationToken cancellationToken = default)
    {
        return dbContext.Database.ExecuteSqlAsync(sql, cancellationToken);
    }

    public Task<int> ExecuteSqlAsync(string sql, IEnumerable<object> parameters, CancellationToken cancellationToken = default)
    {
        return dbContext.Database.ExecuteSqlRawAsync(sql, parameters, cancellationToken);
    }

    public Task<List<TResult>> SqlQueryAsync<TResult>(FormattableString sql, CancellationToken cancellationToken = default)
    {
        return dbContext.Database.SqlQuery<TResult>(sql).ToListAsync(cancellationToken);
    }

    public Task<List<TResult>> SqlQueryAsync<TResult>(string sql, IEnumerable<object> parameters, CancellationToken cancellationToken = default)
    {
        var args = parameters as object[] ?? parameters.ToArray();
        return dbContext.Database.SqlQueryRaw<TResult>(sql, args).ToListAsync(cancellationToken);
    }
}
