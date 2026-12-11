using Microsoft.Extensions.Hosting;
using Void.Composition.Extensions;

namespace Void.Composition.HostedServices;

public sealed class HangfireJobSchedulerHostedService(IServiceProvider serviceProvider) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        serviceProvider.ScheduleJobs();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
