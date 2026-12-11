using Hangfire;
using Hangfire.Correlate;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Void.Composition.Jobs;
using Void.Core.Jobs;

namespace Void.Composition.Extensions;

public static class HangfireJobExtensions
{
    public static IServiceCollection AddHangfireJobs(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddHangfire((serviceProvider, config) =>
        {
            config.UseCorrelate(serviceProvider);
            config
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UsePostgreSqlStorage(options =>
                    options.UseNpgsqlConnection(configuration.GetConnectionString("Default")));
        });

        services.AddHangfireServer();
        services.AddScoped<IJobScheduler, HangfireJobScheduler>();

        return services;
    }

    public static IServiceProvider ScheduleJobs(this IServiceProvider serviceProvider)
    {
        var jobTypes = typeof(IJob).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false }
                           && typeof(IJob).IsAssignableFrom(type));

        foreach (var jobType in jobTypes)
        {
            using var scope = serviceProvider.CreateScope();
            var job = (IJob)scope.ServiceProvider.GetRequiredService(jobType);
            var scheduler = scope.ServiceProvider.GetRequiredService<IJobScheduler>();

            switch (job)
            {
                case IForgetJob forgetJob:
                    scheduler.Enqueue(forgetJob);
                    break;

                case IDelayedJob delayedJob:
                    scheduler.Schedule(delayedJob);
                    break;

                case IRecurringJob recurringJob:
                    scheduler.AddOrUpdateRecurring(recurringJob);
                    break;
            }
        }

        return serviceProvider;
    }
}
