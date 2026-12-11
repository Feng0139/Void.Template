using Microsoft.Extensions.Logging;

namespace Void.Core.Jobs;

/// <summary>
/// No-op <see cref="IJobScheduler"/> used when Hangfire is disabled.
/// Logs a warning for every scheduling attempt so disabled jobs are visible rather than silently dropped.
/// </summary>
public sealed class NullJobScheduler(ILogger<NullJobScheduler> logger) : IJobScheduler
{
    public void Enqueue<TJob>(TJob job) where TJob : IForgetJob
    {
        logger.LogWarning(
            "Hangfire is disabled; job {JobId} ({JobType}) was NOT enqueued.",
            job.JobId, job.GetType().Name);
    }

    public void Schedule<TJob>(TJob job) where TJob : IDelayedJob
    {
        logger.LogWarning(
            "Hangfire is disabled; job {JobId} ({JobType}) was NOT scheduled (delay {Delay}).",
            job.JobId, job.GetType().Name, job.Delay);
    }

    public void AddOrUpdateRecurring<TJob>(TJob job) where TJob : IRecurringJob
    {
        logger.LogWarning(
            "Hangfire is disabled; recurring job {JobId} ({JobType}, cron {Cron}) was NOT registered.",
            job.JobId, job.GetType().Name, job.CronExpression);
    }
}
