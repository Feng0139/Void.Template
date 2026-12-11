using Microsoft.Extensions.Logging;
using Void.Core.Services.ApiKey;

namespace Void.Core.Jobs;

/// <summary>
/// Periodically hard-deletes revoked or expired system and user API keys once their retention
/// period has elapsed, along with any remaining system key role assignments.
/// </summary>
public sealed class CleanupExpiredApiKeysJob(
    IApiKeyManagementService apiKeyManagementService,
    ILogger<CleanupExpiredApiKeysJob> logger)
    : IRecurringJob
{
    public string JobId => "cleanup-expired-api-keys";

    // Daily at 03:15 UTC.
    public string CronExpression => "15 3 * * *";

    public async Task Execute()
    {
        var removed = await apiKeyManagementService.CleanupInactiveKeysAsync();
        if (removed > 0)
            logger.LogInformation("Permanently removed {Count} inactive (revoked/expired) API keys.", removed);
    }
}
