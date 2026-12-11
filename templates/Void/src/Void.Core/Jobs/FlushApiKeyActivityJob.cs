using Microsoft.EntityFrameworkCore;
using Void.Core.Caching.ApiKey;
using Void.Core.Persistence.Entities.ApiKey;
using Void.Core.Persistence.Repositories;

namespace Void.Core.Jobs;

/// <summary>
/// Flushes buffered API key activity (recorded in Redis on each request)
/// back to <c>LastUsedAt</c> for both system and user API keys,
/// keeping the request hot path free of database writes and leaving audit fields untouched.
/// </summary>
public sealed class FlushApiKeyActivityJob(
    IApiKeyActivityTracker activityTracker,
    IRepository<SystemApiKey> systemKeyRepository,
    IRepository<UserAccountApiKey> userKeyRepository)
    : IRecurringJob
{
    public string JobId => "flush-api-key-activity";

    // Every minute; uses targeted ExecuteUpdateAsync so UpdatedAt audit fields are not overwritten.
    public string CronExpression => "* * * * *";

    public async Task Execute()
    {
        await FlushSourceAsync(
            ApiKeySource.System,
            (id, usedAt) => systemKeyRepository
                .Query()
                .Where(key => key.Id == id && (key.LastUsedAt == null || key.LastUsedAt < usedAt))
                .ExecuteUpdateAsync(setters => setters.SetProperty(key => key.LastUsedAt, usedAt)));

        await FlushSourceAsync(
            ApiKeySource.User,
            (id, usedAt) => userKeyRepository
                .Query()
                .Where(key => key.Id == id && (key.LastUsedAt == null || key.LastUsedAt < usedAt))
                .ExecuteUpdateAsync(setters => setters.SetProperty(key => key.LastUsedAt, usedAt)));
    }

    private async Task FlushSourceAsync(ApiKeySource source, Func<Guid, DateTimeOffset, Task<int>> updateAsync)
    {
        var pending = await activityTracker.TakePendingAsync(source);
        if (pending.Count == 0)
            return;

        var remaining = new Dictionary<Guid, DateTimeOffset>(pending);

        try
        {
            foreach (var (id, usedAt) in pending)
            {
                await updateAsync(id, usedAt);
                remaining.Remove(id);
            }
        }
        catch
        {
            // Re-buffer any unflushed entries monotonically so a transient DB error does not lose activity.
            foreach (var (id, usedAt) in remaining)
            {
                try
                {
                    await activityTracker.TouchAsync(source, id, usedAt);
                }
                catch
                {
                    // Best-effort restore; let the original DB exception propagate.
                }
            }

            throw;
        }
    }
}
