using Correlate.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Void.Composition.HostedServices;
using Void.Core.DependencyInjection;
using Void.Core.Extensions;
using Void.Core.Jobs;
using Void.Core.Options;
/*#if (EnableApiKeyClient)
using Void.Core.Services.ApiKey;
#endif*/
/*#if (EnableRbacClient)
using Void.Core.Services.Security;
#endif*/

namespace Void.Composition.Extensions;

public static class CompositionExtensions
{
    public static IServiceCollection AddComposition(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddCore(configuration);
        services.AddDependencies(typeof(CoreModule).Assembly);
        services.AddCorrelate();
        services.AddHttpClients(configuration);
/*#if (EnableApiKeyClient)
        services.AddTypedHttpClient<IRemoteApiKeyClient, RemoteApiKeyClient>(configuration);
#endif*/
/*#if (EnableRbacClient)
        services.AddTypedHttpClient<IRemoteSecurityClient, RemoteSecurityClient>(configuration);
#endif*/
        services.AddRedisCache(configuration);

        services.AddHostedService<DatabaseMigrationHostedService>();

        var hangfireOptions = OptionsExtensions.BindOptions<HangfireOptions>(configuration);
        if (hangfireOptions.Enable)
        {
            services.AddHangfireJobs(configuration);
        }
        else
        {
            // Hangfire is off: keep job scheduling callable but no-op, logging a warning per attempt.
            services.AddScoped<IJobScheduler, NullJobScheduler>();
        }

        // Always run the scheduler pass: with Hangfire on it registers real jobs; with Hangfire off
        // it routes through NullJobScheduler so every skipped job is logged as a warning at startup.
        services.AddHostedService<HangfireJobSchedulerHostedService>();

        return services;
    }
}
