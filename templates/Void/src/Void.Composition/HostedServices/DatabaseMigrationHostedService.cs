using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Void.Core.Persistence.Db;

namespace Void.Composition.HostedServices;

public sealed class DatabaseMigrationHostedService(
    IConfiguration configuration,
    ILogger<DbUpRunner> logger)
    : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:Default is not configured.");

        new DbUpRunner(connectionString, logger).Run();

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
