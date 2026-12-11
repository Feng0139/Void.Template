namespace Void.Core.Jobs;

/// <summary>
/// Abstraction over background job scheduling so that business code does not depend on Hangfire directly.
/// When Hangfire is disabled a no-op implementation is registered instead (see <c>NullJobScheduler</c>).
/// </summary>
public interface IJobScheduler
{
    /// <summary>Enqueues a job for immediate execution.</summary>
    void Enqueue<TJob>(TJob job) where TJob : IForgetJob;

    /// <summary>Schedules a job to run once after its <see cref="IDelayedJob.Delay"/>.</summary>
    void Schedule<TJob>(TJob job) where TJob : IDelayedJob;

    /// <summary>Adds or updates a recurring job using its <see cref="IRecurringJob.CronExpression"/>.</summary>
    void AddOrUpdateRecurring<TJob>(TJob job) where TJob : IRecurringJob;
}
