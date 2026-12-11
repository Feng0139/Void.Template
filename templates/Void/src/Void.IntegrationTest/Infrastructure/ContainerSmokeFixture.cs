using Shouldly;
using Void.Core.Caching;
using Void.Core.Persistence.Db;

namespace Void.IntegrationTest.Infrastructure;

public sealed class ContainerSmokeFixture(IntegrationTestFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task CoreInfrastructure_ConnectsToPostgresAndRedis()
    {
        await Run<VoidDbContext>(async db =>
        {
            (await db.Database.CanConnectAsync(TestCancellationToken)).ShouldBeTrue();
        });

        await Run<IDbSqlExecutor>(async sqlExecutor =>
        {
            var result = await sqlExecutor.SqlQueryAsync<int>($"SELECT 1 AS \"Value\"", TestCancellationToken);
            result.ShouldBe([1]);
        });

        var key = $"smoke:{Guid.NewGuid():N}";
        await Run<ICacheManager>(async cache =>
        {
            await cache.SetAsync(key, new SmokePayload("ok"), TimeSpan.FromMinutes(1), TestCancellationToken);
            var loaded = await cache.GetAsync<SmokePayload>(key, TestCancellationToken);
            loaded.ShouldNotBeNull();
            loaded.Value.ShouldBe("ok");

            await cache.RemoveAsync(key, TestCancellationToken);
            (await cache.ExistsAsync(key, TestCancellationToken)).ShouldBeFalse();
        });
    }

    private sealed record SmokePayload(string Value);
}
