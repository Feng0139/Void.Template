using Microsoft.Extensions.Logging;
using Void.Core.Services.OAuth;

namespace Void.Core.Jobs;

/// <summary>
/// Periodically removes expired, never-used, or long-inactive dynamically registered OAuth clients
/// (RFC 7591) along with their consents and active refresh tokens.
/// </summary>
public sealed class CleanupDynamicOAuthClientsJob(
    IOAuthAppService appService,
    ILogger<CleanupDynamicOAuthClientsJob> logger)
    : IRecurringJob
{
    public string JobId => "cleanup-dynamic-oauth-clients";

    // Daily at 03:00 UTC.
    public string CronExpression => "0 3 * * *";

    public async Task Execute()
    {
        var removed = await appService.CleanupStaleDynamicClientsAsync();
        if (removed > 0)
            logger.LogInformation("Cleaned up {Count} stale dynamically registered OAuth clients.", removed);
    }
}
