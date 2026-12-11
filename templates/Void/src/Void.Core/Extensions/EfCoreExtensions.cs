using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Void.Message.Responses;

namespace Void.Core.Extensions;

/// <summary>
/// Common <see cref="IQueryable{T}"/> helpers built on top of EF Core.
/// </summary>
public static class EfCoreExtensions
{
    /// <summary>
    /// Appends the predicate to the query only when <paramref name="condition"/> is <c>true</c>.
    /// Useful for optional filters in search/query scenarios.
    /// </summary>
    public static IQueryable<T> WhereIf<T>(
        this IQueryable<T> source,
        bool condition,
        Expression<Func<T, bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(predicate);

        return condition ? source.Where(predicate) : source;
    }

    /// <summary>
    /// Projects the query into a <see cref="PagedResult{T}"/>. Executes a <c>COUNT</c>
    /// for <see cref="PagedResult{T}.Total"/> (the total matching records, not the page size)
    /// and then fetches only the requested page. <paramref name="pageIndex"/> is 1-based;
    /// out-of-range values are clamped to a valid range.
    /// </summary>
    public static async Task<PagedResult<T>> ToPageAsync<T>(
        this IQueryable<T> source,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (pageIndex < 1)
            pageIndex = 1;

        if (pageSize < 1)
            pageSize = 1;

        var total = await source.LongCountAsync(cancellationToken).ConfigureAwait(false);

        if (total == 0)
            return new PagedResult<T>([], pageIndex, pageSize, 0);

        var skip = (long)(pageIndex - 1) * pageSize;
        if (skip >= total || skip > int.MaxValue)
            return new PagedResult<T>([], pageIndex, pageSize, total);

        var items = await source
            .Skip((int)skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<T>(items, pageIndex, pageSize, total);
    }

    /// <summary>
    /// Projects the query into a <see cref="PagedResult{T}"/> using ordering before paging.
    /// A deterministic order is required for stable paging across pages.
    /// </summary>
    public static Task<PagedResult<T>> ToPageAsync<T, TKey>(
        this IQueryable<T> source,
        int pageIndex,
        int pageSize,
        Expression<Func<T, TKey>> orderBy,
        bool descending = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(orderBy);

        var ordered = descending ? source.OrderByDescending(orderBy) : source.OrderBy(orderBy);

        return ordered.ToPageAsync(pageIndex, pageSize, cancellationToken);
    }
}
