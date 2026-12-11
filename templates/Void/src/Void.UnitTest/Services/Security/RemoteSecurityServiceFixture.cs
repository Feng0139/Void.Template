using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Void.Core.Caching;
using Void.Core.Options;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;

namespace Void.UnitTest.Services.Security;

public sealed class RemoteSecurityServiceFixture : UnitTestBase
{
    private readonly IRemoteSecurityClient _remoteClient = SubstituteFor<IRemoteSecurityClient>();
    private readonly ICacheManager _cacheManager = SubstituteFor<ICacheManager>();
    private readonly ILogger<RemoteSecurityService> _logger = SubstituteFor<ILogger<RemoteSecurityService>>();

    private RemoteSecurityService CreateSut(string serviceName = "order-service", int cacheTtlSeconds = 30)
    {
        return new RemoteSecurityService(
            _remoteClient,
            _cacheManager,
            Options.Create(new SecurityOptions
            {
                ServiceName = serviceName,
                CenterBaseUrl = "https://auth.example.com",
                CenterApiKey = "sys-key-test",
                CacheTtlSeconds = cacheTtlSeconds
            }),
            _logger);
    }

    private void WirePassThroughCache(Dictionary<string, UserEndpointAccessSnapshotDto> backingStore)
    {
        _cacheManager
            .GetOrSetAsync(
                Arg.Any<string>(),
                Arg.Any<Func<CancellationToken, Task<UserEndpointAccessSnapshotDto>>>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>())
            .Returns(call => ResolveCachedAsync(call, backingStore));
    }

    private static async Task<UserEndpointAccessSnapshotDto?> ResolveCachedAsync(
        NSubstitute.Core.CallInfo call,
        Dictionary<string, UserEndpointAccessSnapshotDto> backingStore)
    {
        var key = call.ArgAt<string>(0);
        if (backingStore.TryGetValue(key, out var cached))
            return cached;

        var factory = call.ArgAt<Func<CancellationToken, Task<UserEndpointAccessSnapshotDto>>>(1);
        var ct = call.ArgAt<CancellationToken>(3);
        var created = await factory(ct);
        backingStore[key] = created;
        return created;
    }

    private static async Task<SystemApiKeyEndpointAccessSnapshotDto?> ResolveSystemKeyCachedAsync(
        NSubstitute.Core.CallInfo call,
        Dictionary<string, SystemApiKeyEndpointAccessSnapshotDto> backingStore)
    {
        var key = call.ArgAt<string>(0);
        if (backingStore.TryGetValue(key, out var cached))
            return cached;

        var factory = call.ArgAt<Func<CancellationToken, Task<SystemApiKeyEndpointAccessSnapshotDto>>>(1);
        var ct = call.ArgAt<CancellationToken>(3);
        var created = await factory(ct);
        backingStore[key] = created;
        return created;
    }

    [Fact]
    public async Task VerifyPermissionEndpointAsync_AllowsSuperAdminWithoutCheckingEndpoints()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new Dictionary<string, UserEndpointAccessSnapshotDto>();
        WirePassThroughCache(store);
        var accountId = Guid.NewGuid();

        _remoteClient.GetUserEndpointSnapshotAsync(accountId, "order-service", Arg.Any<CancellationToken>())
            .Returns(new UserEndpointAccessSnapshotDto(accountId, "order-service", true, []));

        var sut = CreateSut();
        var allowed = await sut.VerifyPermissionEndpointAsync(
            accountId, "api/orders/{id:guid}", "/api/orders/1", "DELETE", ct);

        allowed.ShouldBeTrue();
    }

    [Fact]
    public async Task VerifyPermissionEndpointAsync_CachesSnapshotAndMatchesRouteTemplateOrPath()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new Dictionary<string, UserEndpointAccessSnapshotDto>();
        WirePassThroughCache(store);
        var accountId = Guid.NewGuid();

        _remoteClient.GetUserEndpointSnapshotAsync(accountId, "order-service", Arg.Any<CancellationToken>())
            .Returns(new UserEndpointAccessSnapshotDto(
                accountId,
                "order-service",
                false,
                [new EndpointAccessItem("/api/orders/{id:guid}", "GET")]));

        var sut = CreateSut();

        (await sut.VerifyPermissionEndpointAsync(accountId, "api/orders/{id:guid}", "/api/orders/123", "get", ct)).ShouldBeTrue();
        (await sut.VerifyPermissionEndpointAsync(accountId, "api/orders/{id:guid}", "/api/orders/123", "DELETE", ct)).ShouldBeFalse();
        (await sut.VerifyPermissionEndpointAsync(accountId, "api/other", "/api/other", "GET", ct)).ShouldBeFalse();

        // Snapshot should only be fetched once across all three checks because of caching.
        await _remoteClient.Received(1)
            .GetUserEndpointSnapshotAsync(accountId, "order-service", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyPermissionEndpointAsync_FailsClosedWhenRemoteCenterThrows()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new Dictionary<string, UserEndpointAccessSnapshotDto>();
        WirePassThroughCache(store);
        var accountId = Guid.NewGuid();

        _remoteClient.GetUserEndpointSnapshotAsync(accountId, "order-service", Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Identity Center unreachable"));

        var sut = CreateSut();
        var allowed = await sut.VerifyPermissionEndpointAsync(accountId, "api/orders", "/api/orders", "GET", ct);

        allowed.ShouldBeFalse();
    }

    [Fact]
    public async Task VerifyPermissionEndpointAsync_DeniesEmptyAccountWithoutRemoteCall()
    {
        var ct = TestContext.Current.CancellationToken;
        var sut = CreateSut();
        var allowed = await sut.VerifyPermissionEndpointAsync(Guid.Empty, "api/orders", "/api/orders", "GET", ct);

        allowed.ShouldBeFalse();
        await _remoteClient.DidNotReceiveWithAnyArgs()
            .GetUserEndpointSnapshotAsync(default, default!, ct);
    }

    [Fact]
    public async Task VerifySystemApiKeyEndpointAsync_CachesSnapshotAndMatchesEndpoints()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new Dictionary<string, SystemApiKeyEndpointAccessSnapshotDto>();
        _cacheManager
            .GetOrSetAsync(
                Arg.Any<string>(),
                Arg.Any<Func<CancellationToken, Task<SystemApiKeyEndpointAccessSnapshotDto>>>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>())
            .Returns(call => ResolveSystemKeyCachedAsync(call, store));

        var keyId = Guid.NewGuid();
        _remoteClient.GetSystemApiKeyEndpointSnapshotAsync(keyId, "order-service", Arg.Any<CancellationToken>())
            .Returns(new SystemApiKeyEndpointAccessSnapshotDto(
                keyId,
                "order-service",
                [new EndpointAccessItem("/mcp/tools/read_order", "MCP")]));

        var sut = CreateSut();

        (await sut.VerifySystemApiKeyEndpointAsync(keyId, "/mcp/tools/read_order", "/mcp/tools/read_order", "MCP", ct)).ShouldBeTrue();
        (await sut.VerifySystemApiKeyEndpointAsync(keyId, "/mcp/tools/delete_order", "/mcp/tools/delete_order", "MCP", ct)).ShouldBeFalse();

        await _remoteClient.Received(1)
            .GetSystemApiKeyEndpointSnapshotAsync(keyId, "order-service", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAuthorizedEndpointsAsync_FiltersCandidatesInSingleSnapshotFetch()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new Dictionary<string, UserEndpointAccessSnapshotDto>();
        WirePassThroughCache(store);
        var accountId = Guid.NewGuid();

        _remoteClient.GetUserEndpointSnapshotAsync(accountId, "order-service", Arg.Any<CancellationToken>())
            .Returns(new UserEndpointAccessSnapshotDto(
                accountId,
                "order-service",
                false,
                [new EndpointAccessItem("/mcp/tools/read_order", "MCP")]));

        var sut = CreateSut();
        var candidates = new[]
        {
            new EndpointAccessItem("/mcp/tools/read_order", "MCP"),
            new EndpointAccessItem("/mcp/tools/delete_order", "MCP")
        };

        var authorized = await sut.GetAuthorizedEndpointsAsync(accountId, candidates, ct);

        authorized.ShouldBe([new EndpointAccessItem("/mcp/tools/read_order", "MCP")]);
        await _remoteClient.Received(1)
            .GetUserEndpointSnapshotAsync(accountId, "order-service", Arg.Any<CancellationToken>());
    }
}
