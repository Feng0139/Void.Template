using DryIoc;
using DryIoc.Microsoft.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Respawn;
using Void.Composition;
using Void.Composition.Extensions;
using Void.Core.Persistence.Db;
using Void.Core.Services.Identity;
using Xunit.Sdk;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(Void.IntegrationTest.IntegrationTestFixture))]
[assembly: Parallelization(Mode = ParallelMode.None)]

namespace Void.IntegrationTest;

public sealed class IntegrationTestFixture : IAsyncLifetime
{
    private const string Topic = "integration_test";

    private readonly string _connectionString;
    private Respawner? _respawner;

    public IContainer Container { get; }

    public IntegrationTestFixture()
    {
        var baseConfiguration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        var rawConnectionString = baseConfiguration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        var connectionStringBuilder = new NpgsqlConnectionStringBuilder(rawConnectionString);
        connectionStringBuilder.Database = $"{connectionStringBuilder.Database}_{Topic}";
        _connectionString = connectionStringBuilder.ConnectionString;

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _connectionString
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ICurrentUser>(_ => new IntegrationTestUser());
        services.AddComposition(configuration);

        Container = CompositionRoot.CreateServiceProviderFactory().CreateBuilder(services).Container;
    }

    public async ValueTask InitializeAsync()
    {
        new DbUpRunner(_connectionString, Container.Resolve<ILogger<DbUpRunner>>()).Run();

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var countCmd = new NpgsqlCommand(
            """
            SELECT COUNT(*)
            FROM information_schema.tables
            WHERE table_schema = 'public'
              AND table_type = 'BASE TABLE'
              AND LOWER(table_name) <> 'schemaversions'
            """,
            connection);
        var userTableCount = Convert.ToInt64(await countCmd.ExecuteScalarAsync());
        if (userTableCount > 0)
        {
            _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
            {
                DbAdapter = DbAdapter.Postgres,
                SchemasToInclude = ["public"],
                TablesToIgnore = ["schemaversions"]
            });
        }
    }

    public async Task ResetDatabaseAsync()
    {
        if (_respawner is null)
            return;

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await _respawner.ResetAsync(connection);
    }

    public async Task<TResult> ExecuteInScopeAsync<TResult>(
        Func<IResolverContext, Task<TResult>> action,
        Action<IContainer>? extraRegistration = null)
    {
        if (extraRegistration is null)
        {
            using var serviceScope = Container.Resolve<IServiceScopeFactory>().CreateScope();
            var scope = ((DryIocServiceProvider)serviceScope.ServiceProvider).Container;
            return await action(scope);
        }

        using var child = Container.CreateChild(RegistrySharing.CloneAndDropCache);
        extraRegistration(child);
        using var childScope = child.OpenScope();
        childScope.Use<IServiceProvider>(childScope);
        return await action(childScope);
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();

        using (var serviceScope = Container.Resolve<IServiceScopeFactory>().CreateScope())
        {
            var context = serviceScope.ServiceProvider.GetRequiredService<VoidDbContext>();
            await context.Database.EnsureDeletedAsync();
        }

        Container.Dispose();
    }
}
