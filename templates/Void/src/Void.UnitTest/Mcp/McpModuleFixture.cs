using System.ComponentModel;
using System.Security.Claims;
using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Shouldly;
using Void.Api.Mcp;
//#if (IncludeRBAC)
using Void.Api.Mcp.Authorization;
//#endif
using Void.Api.Mcp.Errors;
using Void.Api.Mcp.Execution;
using Void.Api.Mcp.Middlewares;
using Void.Composition;
using Void.Core.Exceptions;
using Void.Core.Options;
using Void.Core.Resources;
//#if (IncludeRBAC)
using Void.Core.Services.Security;
using Void.Message.Attributes;
using Void.Message.Dto.Security;
//#endif
using Void.Message.Responses;

namespace Void.UnitTest.Mcp;

public sealed class McpModuleFixture : UnitTestBase
{
    private enum SampleStatus
    {
        Inactive = 0,
        Active = 1
    }

    public sealed record SampleItem(string Key, string Value);

    private sealed class SampleTools
    {
        [McpServerTool(Name = "read_order")]
        [Description("Reads an order by id.")]
        public static string ReadOrder() => "ok";

        [McpServerTool(Name = "delete_order")]
        [Description("Deletes an order by id.")]
        public static string DeleteOrder() => "deleted";

        [McpServerTool(Name = "public_ping")]
        [AllowAnonymous]
        public static string PublicPing() => "pong";

//#if (IncludeRBAC)
        [McpServerTool(Name = "my_profile")]
        [SkipPermissionCheck]
        public static string MyProfile() => "me";
//#endif
    }

    [McpServerToolType]
    private sealed class DryIocArrayParamTools
    {
        [McpServerTool(Name = "assign_items", ReadOnly = false, Destructive = false, OpenWorld = false)]
        [Description("Assigns items to a target entity.")]
        public static CallToolResult AssignItems(
            IMcpToolExecutor executor,
            [Description("Target entity UUID.")] Guid targetId,
            [Description("Item UUIDs to assign.")] IReadOnlyList<Guid> itemIds,
            [Description("Metadata entries.")] IReadOnlyList<SampleItem> entries)
            => McpToolResult.Ok(new { targetId, count = itemIds.Count + entries.Count });
    }

    private sealed class CustomOrderNextStepProvider : IMcpNextStepProvider
    {
        public int Order => -10;

        public string? Resolve(McpErrorContext context)
            => string.Equals(context.ErrorCode, "ORDER_ALREADY_SHIPPED", StringComparison.OrdinalIgnoreCase)
                ? "Inspect shipment status before attempting cancellation."
                : null;
    }

    private sealed class CustomRateLimitException(string message) : Exception(message);

    private sealed class CustomExceptionMapper : IMcpExceptionMapper
    {
        public int Order => -10;

        public McpErrorDescriptor? Map(Exception exception, IStringLocalizer<ErrorMessages>? localizer)
            => exception is CustomRateLimitException ex
                ? new McpErrorDescriptor("RATE_LIMITED", ex.Message, NextStep: "Wait briefly and retry with backoff.")
                : null;
    }

    private sealed class GuardrailCallMiddleware : IMcpToolCallMiddleware
    {
        public int Order => McpMiddlewareOrders.Truncation - 50;

        public ValueTask<CallToolResult> InvokeAsync(
            McpToolCallContext context,
            Func<CancellationToken, ValueTask<CallToolResult>> next,
            CancellationToken cancellationToken)
        {
            if (string.Equals(context.ToolName, "delete_order", StringComparison.OrdinalIgnoreCase))
                return ValueTask.FromResult(McpToolResult.Error("BLOCKED_BY_GUARDRAIL", "Blocked by custom middleware"));

            return next(cancellationToken);
        }
    }

//#if (IncludeRBAC)
    private sealed class OAuthClientAuthorizer : IMcpPrincipalAuthorizer
    {
        public int Order => 50;

        public bool CanHandle(ClaimsPrincipal principal)
            => !string.IsNullOrWhiteSpace(principal.FindFirstValue("oauth_client_id"));

        public Task<IReadOnlySet<EndpointAccessItem>> GetAuthorizedEndpointsAsync(
            ClaimsPrincipal principal,
            IEndpointAuthorizationService authorizationService,
            IReadOnlyCollection<EndpointAccessItem> candidates,
            CancellationToken cancellationToken)
        {
            var allowed = candidates
                .Where(c => c.Endpoint.EndsWith("/read_order", StringComparison.OrdinalIgnoreCase))
                .ToHashSet();
            return Task.FromResult<IReadOnlySet<EndpointAccessItem>>(allowed);
        }

        public Task<bool> VerifyEndpointAsync(
            ClaimsPrincipal principal,
            IEndpointAuthorizationService authorizationService,
            string endpoint,
            string method,
            CancellationToken cancellationToken)
            => Task.FromResult(endpoint.EndsWith("/read_order", StringComparison.OrdinalIgnoreCase));
    }
//#endif

    private static IReadOnlyList<McpServerTool> CreateSampleTools()
    {
        return
        [
            McpServerTool.Create(typeof(SampleTools).GetMethod(nameof(SampleTools.ReadOrder))!),
            McpServerTool.Create(typeof(SampleTools).GetMethod(nameof(SampleTools.DeleteOrder))!),
            McpServerTool.Create(typeof(SampleTools).GetMethod(nameof(SampleTools.PublicPing))!)
//#if (IncludeRBAC)
            , McpServerTool.Create(typeof(SampleTools).GetMethod(nameof(SampleTools.MyProfile))!)
//#endif
        ];
    }

    private static IConfiguration CreateMcpConfiguration(int maxResultChars = 32_768)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mcp:Enable"] = "true",
                ["Mcp:Path"] = "/mcp",
                ["Mcp:ServerName"] = "Void.UnitTest",
                ["Mcp:ServerVersion"] = "1.0.0",
                ["Mcp:MaxResultChars"] = maxResultChars.ToString(),
                ["Mcp:Stateless"] = "true"
            })
            .Build();
    }

//#if (IncludeRBAC)
    [Fact]
    public void DiscoverToolEndpoints_RegistersOnlyProtectedToolsUnderMcpMethod()
    {
        var tools = CreateSampleTools();

        var endpoints = McpToolEndpointDiscovery.DiscoverToolEndpoints(tools);

        endpoints.Count.ShouldBe(2);
        endpoints.Select(item => (item.Controller, item.Endpoint, item.Method)).ShouldBe(
        [
            ("Mcp", "/mcp/tools/delete_order", "MCP"),
            ("Mcp", "/mcp/tools/read_order", "MCP")
        ]);
    }

    [Fact]
    public async Task FilterListTools_FiltersUnauthorizedToolsForUserAndSystemApiKey()
    {
        var ct = TestContext.Current.CancellationToken;
        var tools = CreateSampleTools();
        var authService = SubstituteFor<IEndpointAuthorizationService>();
        var accountId = Guid.NewGuid();
        var systemKeyId = Guid.NewGuid();

        var readEndpoint = new EndpointAccessItem("/mcp/tools/read_order", "MCP");
        var deleteEndpoint = new EndpointAccessItem("/mcp/tools/delete_order", "MCP");

        authService
            .GetAuthorizedEndpointsAsync(accountId, Arg.Any<IReadOnlyCollection<EndpointAccessItem>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<EndpointAccessItem> { readEndpoint });

        authService
            .GetAuthorizedSystemApiKeyEndpointsAsync(systemKeyId, Arg.Any<IReadOnlyCollection<EndpointAccessItem>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<EndpointAccessItem> { deleteEndpoint });

        var services = new ServiceCollection();
        services.AddSingleton(authService);
        foreach (var tool in tools)
            services.AddSingleton(tool);
        await using var provider = services.BuildServiceProvider();

        var filter = McpToolFilters.FilterListTools((_, _) =>
            ValueTask.FromResult(new ListToolsResult
            {
                Tools = tools.Select(t => t.ProtocolTool).ToList()
            }));

        // User principal (JWT / User API Key)
        var mockServer = SubstituteFor<McpServer>();
        var userContext = new RequestContext<ListToolsRequestParams>(
            mockServer, new JsonRpcRequest { Method = "tools/list" }, new ListToolsRequestParams())
        {
            Services = provider,
            User = CreateUserPrincipal(accountId)
        };
        var userResult = await filter(userContext, ct);
        userResult.Tools.Select(t => t.Name).OrderBy(n => n).ShouldBe(["my_profile", "public_ping", "read_order"]);

        // System API Key principal
        var systemContext = new RequestContext<ListToolsRequestParams>(
            mockServer, new JsonRpcRequest { Method = "tools/list" }, new ListToolsRequestParams())
        {
            Services = provider,
            User = CreateSystemKeyPrincipal(systemKeyId)
        };
        var systemResult = await filter(systemContext, ct);
        systemResult.Tools.Select(t => t.Name).OrderBy(n => n).ShouldBe(["delete_order", "my_profile", "public_ping"]);
    }

    [Fact]
    public async Task FilterCallTool_EnforcesRbacForUserSystemKeyAndExemptTools()
    {
        var ct = TestContext.Current.CancellationToken;
        var tools = CreateSampleTools();
        var authService = SubstituteFor<IEndpointAuthorizationService>();
        var accountId = Guid.NewGuid();
        var systemKeyId = Guid.NewGuid();

        authService.VerifyPermissionEndpointAsync(
                accountId, "/mcp/tools/delete_order", "/mcp/tools/delete_order", "MCP", Arg.Any<CancellationToken>())
            .Returns(false);
        authService.VerifySystemApiKeyEndpointAsync(
                systemKeyId, "/mcp/tools/delete_order", "/mcp/tools/delete_order", "MCP", Arg.Any<CancellationToken>())
            .Returns(true);

        var services = new ServiceCollection();
        services.AddSingleton(authService);
        services.AddSingleton(CreateLocalizer<ErrorMessages>());
        foreach (var tool in tools)
            services.AddSingleton(tool);
        await using var provider = services.BuildServiceProvider();

        var invoked = false;
        var filter = McpToolFilters.FilterCallTool((_, _) =>
        {
            invoked = true;
            return ValueTask.FromResult(McpToolResult.Ok("ok"));
        });

        // Denied user tool call returns RBAC_FORBIDDEN without invoking handler
        var deniedContext = CreateCallContext("delete_order", tools[1], provider, CreateUserPrincipal(accountId));
        var deniedResult = await filter(deniedContext, ct);
        invoked.ShouldBeFalse();
        deniedResult.IsError.ShouldBe(true);
        ExtractText(deniedResult).ShouldContain("RBAC_FORBIDDEN");
        ExtractText(deniedResult).ShouldContain("Next step:");

        // Authorized system API key tool call invokes handler
        var allowedSystemContext = CreateCallContext("delete_order", tools[1], provider, CreateSystemKeyPrincipal(systemKeyId));
        var allowedSystemResult = await filter(allowedSystemContext, ct);
        invoked.ShouldBeTrue();
        allowedSystemResult.IsError.ShouldBe(false);

        // [SkipPermissionCheck] tool bypasses RBAC lookup
        var exemptContext = CreateCallContext("my_profile", tools[3], provider, CreateUserPrincipal(accountId));
        var exemptResult = await filter(exemptContext, ct);
        exemptResult.IsError.ShouldBe(false);
        await authService.DidNotReceive().VerifyPermissionEndpointAsync(
            accountId, "/mcp/tools/my_profile", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
//#endif

    [Fact]
    public async Task FilterCallTool_TranslatesDomainAndValidationExceptions()
    {
        var ct = TestContext.Current.CancellationToken;
        var tools = CreateSampleTools();
        var accountId = Guid.NewGuid();

        var services = new ServiceCollection();
        services.AddSingleton(CreateLocalizer<ErrorMessages>());
        foreach (var tool in tools)
            services.AddSingleton(tool);
        await using var provider = services.BuildServiceProvider();

        var context = CreateCallContext("public_ping", tools[2], provider, CreateUserPrincipal(accountId));

        var businessFilter = McpToolFilters.FilterCallTool((_, _) =>
            throw new ForbiddenException("Action forbidden", "CUSTOM_FORBIDDEN"));
        var businessResult = await businessFilter(context, ct);
        businessResult.IsError.ShouldBe(true);
        ExtractText(businessResult).ShouldContain("CUSTOM_FORBIDDEN");
        ExtractText(businessResult).ShouldContain("Next step:");
        businessResult.StructuredContent.ShouldNotBeNull();
        businessResult.StructuredContent.Value.GetProperty("errorCode").GetString().ShouldBe("CUSTOM_FORBIDDEN");
        businessResult.StructuredContent.Value.GetProperty("nextStep").GetString().ShouldNotBeNullOrWhiteSpace();

        var validationFilter = McpToolFilters.FilterCallTool((_, _) =>
            throw new ValidationException([new ValidationFailure("OrderId", "OrderId is required")]));
        var valResult = await validationFilter(context, ct);
        valResult.IsError.ShouldBe(true);
        var valText = ExtractText(valResult);
        valText.ShouldContain("VALIDATION_FAILED");
        valText.ShouldContain("OrderId is required");
        valText.ShouldContain("Next step:");
        valResult.StructuredContent.ShouldNotBeNull();
        valResult.StructuredContent.Value.GetProperty("nextStep").GetString().ShouldNotBeNull().ShouldContain("errors");
    }

    [Fact]
    public async Task FilterCallTool_TruncatesOversizedResultSafelyWithNextStep()
    {
        var ct = TestContext.Current.CancellationToken;
        var tools = CreateSampleTools();
        var accountId = Guid.NewGuid();

        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new McpOptions { MaxResultChars = 40 }));
        foreach (var tool in tools)
            services.AddSingleton(tool);
        await using var provider = services.BuildServiceProvider();

        var longPayload = new string('a', 120);
        var filter = McpToolFilters.FilterCallTool((_, _) =>
            ValueTask.FromResult(McpToolResult.Ok(new { message = longPayload })));

        var context = CreateCallContext("public_ping", tools[2], provider, CreateUserPrincipal(accountId));
        var result = await filter(context, ct);

        result.IsError.ShouldBe(false);
        result.Content.Count.ShouldBe(2);
        var blocks = result.Content.OfType<TextContentBlock>().ToArray();
        blocks[0].Text.Length.ShouldBeLessThanOrEqualTo(40);
        blocks[1].Text.ShouldContain("Next step:");
        result.StructuredContent.ShouldNotBeNull();
        result.StructuredContent.Value.GetProperty("truncated").GetBoolean().ShouldBeTrue();
        result.StructuredContent.Value.GetProperty("totalChars").GetInt32().ShouldBeGreaterThan(40);
        result.StructuredContent.Value.GetProperty("nextStep").GetString().ShouldNotBeNullOrWhiteSpace();

        // Surrogate pair safety: never cut between high and low surrogate
        var emojiText = "abc\U0001F680xyz";
        McpToolResult.CutAt(emojiText, 4).ShouldBe(3);
    }

    [Fact]
    public async Task ExecuteAsync_UnwrapsSuccessResponseAndCapturesBusinessException()
    {
        var ct = TestContext.Current.CancellationToken;
        var localizer = CreateLocalizer<ErrorMessages>();

        var ok = await McpToolResult.ExecuteAsync(
            () => Task.FromResult(VoidResponse<object>.Ok(new { id = 42, status = SampleStatus.Active })),
            localizer,
            cancellationToken: ct);
        ok.IsError.ShouldBe(false);
        using (var doc = JsonDocument.Parse(ExtractText(ok)))
        {
            doc.RootElement.GetProperty("id").GetInt32().ShouldBe(42);
            doc.RootElement.GetProperty("status").GetString().ShouldBe("Active");
        }
        ok.StructuredContent.ShouldNotBeNull();
        ok.StructuredContent.Value.GetProperty("truncated").GetBoolean().ShouldBeFalse();
        ok.StructuredContent.Value.GetProperty("data").GetProperty("status").GetString().ShouldBe("Active");

        var failed = await McpToolResult.ExecuteAsync<string>(
            () => throw new NotFoundException("Order missing", "ORDER_NOT_FOUND"),
            localizer,
            cancellationToken: ct);
        failed.IsError.ShouldBe(true);
        ExtractText(failed).ShouldContain("ORDER_NOT_FOUND");
        ExtractText(failed).ShouldContain("Next step:");
        failed.StructuredContent.ShouldNotBeNull();
        failed.StructuredContent.Value.GetProperty("nextStep").GetString().ShouldNotBeNull().ShouldContain("UUID");
    }

    [Fact]
    public async Task McpToolExecutor_DispatchesMediatorAndUsesConfiguredErrorPipeline()
    {
        var ct = TestContext.Current.CancellationToken;
        var mediator = SubstituteFor<IMediator>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddSingleton(mediator);
        services.AddSingleton(CreateLocalizer<ErrorMessages>());
        services.AddMcpModule(CreateMcpConfiguration(), mcp => mcp
            .AddNextStepProvider<CustomOrderNextStepProvider>());

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var executor = scope.ServiceProvider.GetRequiredService<IMcpToolExecutor>();

        var ok = await executor.ExecuteAsync(
            (_, _) => ValueTask.FromResult(VoidResponse<object>.Ok(new { status = SampleStatus.Active })),
            "sample_tool",
            ct);
        ok.IsError.ShouldBe(false);
        ok.StructuredContent.ShouldNotBeNull();
        ok.StructuredContent.Value.GetProperty("data").GetProperty("status").GetString().ShouldBe("Active");

        var err = await executor.ExecuteAsync(
            (_, _) => ValueTask.FromResult(VoidResponse.Fail("Already shipped", "ORDER_ALREADY_SHIPPED")),
            "cancel_order",
            ct);
        err.IsError.ShouldBe(true);
        err.StructuredContent.ShouldNotBeNull();
        err.StructuredContent.Value.GetProperty("nextStep").GetString().ShouldNotBeNull().ShouldContain("shipment status");
    }

    [Fact]
    public void AddMcpModule_ResolvesToolsAndArraySchemasCleanlyUnderDryIocContainer()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddMcpModule(CreateMcpConfiguration(), mcp =>
            mcp.AddToolsFromAssembly(typeof(DryIocArrayParamTools).Assembly));

        var factory = CompositionRoot.CreateServiceProviderFactory();
        var container = factory.CreateBuilder(services);
        using var provider = factory.CreateServiceProvider(container) as IDisposable;
        var sp = (IServiceProvider)provider!;
        var resolved = sp.GetServices<McpServerTool>().ToArray();

        var byName = resolved.ToDictionary(tool => tool.ProtocolTool.Name, StringComparer.OrdinalIgnoreCase);
        byName.ShouldContainKey("get_current_identity");
        byName.ShouldContainKey("assign_items");

        if (byName["get_current_identity"].ProtocolTool.InputSchema.TryGetProperty("properties", out var idProps))
            idProps.TryGetProperty("jsonOptions", out _).ShouldBeFalse();

        // Verify DryIoc does NOT misclassify IReadOnlyList<T> parameters as DI services and strip them from InputSchema
        var assignSchema = byName["assign_items"].ProtocolTool.InputSchema;
        var assignProps = assignSchema.GetProperty("properties");
        assignProps.TryGetProperty("executor", out _).ShouldBeFalse();
        assignProps.TryGetProperty("targetId", out _).ShouldBeTrue();
        assignProps.TryGetProperty("itemIds", out var itemIdsSchema).ShouldBeTrue();
        itemIdsSchema.GetProperty("type").GetString().ShouldBe("array");
        assignProps.TryGetProperty("entries", out var entriesSchema).ShouldBeTrue();
        entriesSchema.GetProperty("type").GetString().ShouldBe("array");
        var entryProps = entriesSchema.GetProperty("items").GetProperty("properties");
        entryProps.TryGetProperty("key", out _).ShouldBeTrue();
        entryProps.TryGetProperty("value", out _).ShouldBeTrue();

        // Verify pluggable contracts auto-discover cleanly under DryIoc
        sp.GetServices<IMcpToolCallMiddleware>().Count().ShouldBeGreaterThanOrEqualTo(2);
        sp.GetServices<IMcpExceptionMapper>().Count().ShouldBeGreaterThanOrEqualTo(1);
        var resolver = sp.GetRequiredService<IMcpNextStepResolver>();
        resolver.Resolve(new McpErrorContext("UNKNOWN_CODE", new NotFoundException("missing", "UNKNOWN_CODE"))).ShouldContain("UUID");

//#if (IncludeRBAC)
        sp.GetServices<IMcpPrincipalAuthorizer>().Count().ShouldBeGreaterThanOrEqualTo(2);
        McpToolEndpointDiscovery.DiscoverToolEndpoints(resolved)
            .ShouldNotContain(item => item.Endpoint == "/mcp/tools/get_current_identity");
//#endif
    }

    [Fact]
    public async Task McpModuleBuilder_SupportsPluggableMiddlewareAuthorizerMapperAndNextSteps()
    {
        var ct = TestContext.Current.CancellationToken;
        var tools = CreateSampleTools();
//#if (IncludeRBAC)
        var authService = SubstituteFor<IEndpointAuthorizationService>();
//#endif

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
//#if (IncludeRBAC)
        services.AddSingleton(authService);
//#endif
        services.AddSingleton(CreateLocalizer<ErrorMessages>());
        services.AddMcpModule(CreateMcpConfiguration(), mcp =>
        {
            mcp.AddNextStepProvider<CustomOrderNextStepProvider>()
                .AddExceptionMapper<CustomExceptionMapper>()
                .AddCallMiddleware<GuardrailCallMiddleware>();
//#if (IncludeRBAC)
            mcp.AddPrincipalAuthorizer<OAuthClientAuthorizer>();
//#endif
        });
        foreach (var tool in tools)
            services.AddSingleton(tool);
        await using var provider = services.BuildServiceProvider();

        // 1. Pluggable IMcpNextStepProvider
        var resolver = provider.GetRequiredService<IMcpNextStepResolver>();
        resolver.Resolve(new McpErrorContext("ORDER_ALREADY_SHIPPED")).ShouldContain("shipment status");
        resolver.Resolve(new McpErrorContext("RBAC_FORBIDDEN")).ShouldContain("RBAC permission");

        var clientPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("oauth_client_id", "svc-orders")], "OAuthClient"));

//#if (IncludeRBAC)
        // 2. Pluggable IMcpPrincipalAuthorizer in tools/list
        var listFilter = McpToolFilters.FilterListTools((_, _) =>
            ValueTask.FromResult(new ListToolsResult { Tools = tools.Select(t => t.ProtocolTool).ToList() }));
        var listContext = new RequestContext<ListToolsRequestParams>(
            SubstituteFor<McpServer>(), new JsonRpcRequest { Method = "tools/list" }, new ListToolsRequestParams())
        {
            Services = provider,
            User = clientPrincipal
        };
        var listResult = await listFilter(listContext, ct);
        listResult.Tools.Select(t => t.Name).OrderBy(n => n).ShouldBe(["my_profile", "public_ping", "read_order"]);

        authService.VerifyPermissionEndpointAsync(
                Arg.Any<Guid>(), "/mcp/tools/delete_order", "/mcp/tools/delete_order", "MCP", Arg.Any<CancellationToken>())
            .Returns(true);
//#endif

        // 3. Pluggable IMcpToolCallMiddleware intercepts before tool invocation
        var invoked = false;
        var callFilter = McpToolFilters.FilterCallTool((_, _) =>
        {
            invoked = true;
            return ValueTask.FromResult(McpToolResult.Ok("should-not-run"));
        });
        var blockedContext = CreateCallContext("delete_order", tools[1], provider, CreateUserPrincipal(Guid.NewGuid()));
        var blockedResult = await callFilter(blockedContext, ct);
        invoked.ShouldBeFalse();
        blockedResult.IsError.ShouldBe(true);
        ExtractText(blockedResult).ShouldContain("BLOCKED_BY_GUARDRAIL");

        // 4. Pluggable IMcpExceptionMapper translates custom exception through ExceptionHandlingMcpCallMiddleware
        var exceptionFilter = McpToolFilters.FilterCallTool((_, _) =>
            throw new CustomRateLimitException("Too many requests"));
        var rateLimitedContext = CreateCallContext("public_ping", tools[2], provider, clientPrincipal);
        var rateLimitedResult = await exceptionFilter(rateLimitedContext, ct);
        rateLimitedResult.IsError.ShouldBe(true);
        rateLimitedResult.StructuredContent.ShouldNotBeNull();
        rateLimitedResult.StructuredContent.Value.GetProperty("errorCode").GetString().ShouldBe("RATE_LIMITED");
        rateLimitedResult.StructuredContent.Value.GetProperty("nextStep").GetString().ShouldNotBeNull().ShouldContain("backoff");
    }

    private RequestContext<CallToolRequestParams> CreateCallContext(
        string toolName,
        McpServerTool matchedTool,
        IServiceProvider services,
        ClaimsPrincipal principal)
    {
        return new RequestContext<CallToolRequestParams>(
            SubstituteFor<McpServer>(),
            new JsonRpcRequest { Method = "tools/call" },
            new CallToolRequestParams { Name = toolName })
        {
            MatchedPrimitive = matchedTool,
            Services = services,
            User = principal
        };
    }

    private static ClaimsPrincipal CreateUserPrincipal(Guid accountId)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, accountId.ToString())], "Bearer");
        return new ClaimsPrincipal(identity);
    }

//#if (IncludeRBAC)
    private static ClaimsPrincipal CreateSystemKeyPrincipal(Guid systemApiKeyId)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("api_key_kind", "System"),
            new Claim("api_key_id", systemApiKeyId.ToString()),
            new Claim(ClaimTypes.Name, "void-bot")
        ], "ApiKey");
        return new ClaimsPrincipal(identity);
    }
//#endif

    private static string ExtractText(CallToolResult result)
    {
        var block = result.Content.OfType<TextContentBlock>().ShouldHaveSingleItem();
        return block.Text;
    }
}
