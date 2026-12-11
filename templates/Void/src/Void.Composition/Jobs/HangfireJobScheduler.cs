using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Void.Core.Jobs;

namespace Void.Composition.Jobs;

/// <summary>Hangfire-backed implementation of <see cref="IJobScheduler"/>.</summary>
public sealed class HangfireJobScheduler(
    IBackgroundJobClient backgroundJobClient,
    IRecurringJobManager recurringJobManager)
    : IJobScheduler
{
    public void Enqueue<TJob>(TJob job) where TJob : IForgetJob
    {
        backgroundJobClient.Create(CreateJob(job), new EnqueuedState());
    }

    public void Schedule<TJob>(TJob job) where TJob : IDelayedJob
    {
        backgroundJobClient.Create(CreateJob(job), new ScheduledState(job.Delay));
    }

    public void AddOrUpdateRecurring<TJob>(TJob job) where TJob : IRecurringJob
    {
        recurringJobManager.AddOrUpdate(job.JobId, CreateJob(job), job.CronExpression, new RecurringJobOptions());
    }

    private static Job CreateJob(IJob job)
    {
        // Always bind to the concrete implementation type so Hangfire resolves the exact job
        // class from DI rather than the shared IJob / IRecurringJob interface.
        var jobType = job.GetType();
        var method = jobType.GetMethod(nameof(IJob.Execute), Type.EmptyTypes)
            ?? throw new InvalidOperationException($"Job type '{jobType.FullName}' does not expose parameterless {nameof(IJob.Execute)}().");

        return new Job(jobType, method);
    }
}
