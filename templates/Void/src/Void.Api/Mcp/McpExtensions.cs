using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using Void.Api.Mcp.Errors;
using Void.Api.Mcp.Execution;
using Void.Core.Extensions;
using Void.Core.Options;

namespace Void.Api.Mcp;

public static class McpExtensions
{
    public static IServiceCollection AddMcpModule(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<McpModuleBuilder>? configure = null)
    {
        var mcpOptions = OptionsExtensions.BindOptions<McpOptions>(configuration);
        if (!mcpOptions.Enable)
            return services;

        var builder = new McpModuleBuilder(services)
            .AddFromAssembly(typeof(McpExtensions).Assembly);
        configure?.Invoke(builder);

        services.AddAuthorizationBuilder()
            .AddPolicy(McpConstants.AuthorizationPolicy, policy =>
            {
                policy.RequireAuthenticatedUser();
                foreach (var configurePolicy in builder.AuthorizationConfigurators)
                    configurePolicy(policy);
            });

        var jsonOptions = new McpJsonOptions();
        foreach (var configureJson in builder.JsonConfigurators)
            configureJson(jsonOptions.SerializerOptions);
        services.TryAddSingleton(jsonOptions);

        McpModuleBuilder.RegisterDiscoveredExtensions(services, builder.ExtensionAssemblies);
        services.TryAddSingleton<IMcpNextStepResolver, McpNextStepResolver>();
        services.TryAddScoped<IMcpToolExecutor, McpToolExecutor>();

        var mcpServerBuilder = services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation
                {
                    Name = string.IsNullOrWhiteSpace(mcpOptions.ServerName) ? "Void.Template" : mcpOptions.ServerName,
                    Version = string.IsNullOrWhiteSpace(mcpOptions.ServerVersion) ? "1.0.0" : mcpOptions.ServerVersion
                };

                if (!string.IsNullOrWhiteSpace(mcpOptions.ServerInstructions))
                    options.ServerInstructions = mcpOptions.ServerInstructions;

                foreach (var configureServer in builder.ServerConfigurators)
                    configureServer(options);
            })
            .WithHttpTransport(options =>
            {
                options.Stateless = mcpOptions.Stateless;
            })
            .WithRequestFilters(filters =>
            {
//#if (IncludeRBAC)
                filters.AddListToolsFilter(McpToolFilters.FilterListTools);
//#endif
                filters.AddCallToolFilter(McpToolFilters.FilterCallTool);
            });

        foreach (var assembly in builder.ToolAssemblies)
            McpToolRegistrar.RegisterToolsFromAssembly(services, assembly, jsonOptions.SerializerOptions);

        foreach (var configureServerBuilder in builder.ServerBuilderConfigurators)
            configureServerBuilder(mcpServerBuilder);

        return services;
    }

    public static WebApplication MapMcpModule(this WebApplication app)
    {
        var mcpOptions = OptionsExtensions.BindOptions<McpOptions>(app.Configuration);
        if (!mcpOptions.Enable)
            return app;

        var path = NormalizeMcpPath(mcpOptions);

        app.MapMcp(path)
            .RequireAuthorization(McpConstants.AuthorizationPolicy)
            .ExcludeFromDescription();

        // RFC 9728 OAuth 2.0 Protected Resource Metadata (root and path-scoped forms).
//#if (EnableOAuthServer)
        var metadataHandler = (
            HttpContext httpContext,
            IOptions<McpOptions> mcpOpts,
            IOptions<JwtOptions> jwtOpts,
            IOptions<OAuthOptions> oauthOpts) =>
        {
            httpContext.Response.Headers.CacheControl = "no-cache";
            return Results.Ok(BuildProtectedResourceMetadata(
                httpContext.Request, mcpOpts.Value, jwtOpts.Value, oauthOpts.Value));
        };
//#endif
/*#if (!EnableOAuthServer)
        var metadataHandler = (
            HttpContext httpContext,
            IOptions<McpOptions> mcpOpts,
            IOptions<JwtOptions> jwtOpts) =>
        {
            httpContext.Response.Headers.CacheControl = "no-cache";
            return Results.Ok(BuildProtectedResourceMetadata(
                httpContext.Request, mcpOpts.Value, jwtOpts.Value));
        };
#endif*/

        app.MapGet("/.well-known/oauth-protected-resource", metadataHandler)
            .AllowAnonymous()
            .ExcludeFromDescription();

        app.MapGet($"/.well-known/oauth-protected-resource{path}", metadataHandler)
            .AllowAnonymous()
            .ExcludeFromDescription();

        return app;
    }

    public static string NormalizeMcpPath(McpOptions mcpOptions)
    {
        var path = string.IsNullOrWhiteSpace(mcpOptions.Path) ? "/mcp" : mcpOptions.Path.Trim();
        if (!path.StartsWith('/'))
            path = "/" + path;
        return path.TrimEnd('/');
    }

    public static string BuildResourceMetadataUrl(HttpRequest request, McpOptions mcpOptions)
    {
        var baseUrl = $"{request.Scheme}://{request.Host}{request.PathBase}".TrimEnd('/');
        var mcpPath = NormalizeMcpPath(mcpOptions);
        return $"{baseUrl}/.well-known/oauth-protected-resource{mcpPath}";
    }

    public static string BuildWwwAuthenticateHeader(
        HttpRequest request, McpOptions mcpOptions, string? error = null, string? errorDescription = null)
    {
        var resourceMetadataUrl = BuildResourceMetadataUrl(request, mcpOptions);
        var parts = new List<string> { $"resource_metadata=\"{resourceMetadataUrl}\"" };

        if (!string.IsNullOrWhiteSpace(error))
            parts.Add($"error=\"{error.Replace("\"", "\\\"")}\"");

        if (!string.IsNullOrWhiteSpace(errorDescription))
            parts.Add($"error_description=\"{errorDescription.Replace("\"", "\\\"")}\"");

        return $"Bearer {string.Join(", ", parts)}";
    }

//#if (EnableOAuthServer)
    public static IReadOnlyDictionary<string, object> BuildProtectedResourceMetadata(
        HttpRequest request, McpOptions mcpOptions, JwtOptions jwtOptions, OAuthOptions oauthOptions)
    {
        var scopesSupported = oauthOptions.Server.DynamicClientRegistration.GetEffectiveAllowedScopes(oauthOptions.Server);
        return BuildProtectedResourceMetadataCore(request, mcpOptions, jwtOptions, scopesSupported);
    }
//#endif

    public static IReadOnlyDictionary<string, object> BuildProtectedResourceMetadata(
        HttpRequest request, McpOptions mcpOptions, JwtOptions jwtOptions)
    {
        return BuildProtectedResourceMetadataCore(
            request, mcpOptions, jwtOptions, ["openid", "profile", "email", "offline_access"]);
    }

    private static IReadOnlyDictionary<string, object> BuildProtectedResourceMetadataCore(
        HttpRequest request, McpOptions mcpOptions, JwtOptions jwtOptions, string[] scopesSupported)
    {
        var baseUrl = $"{request.Scheme}://{request.Host}{request.PathBase}".TrimEnd('/');
        var mcpPath = NormalizeMcpPath(mcpOptions);
        var authServer = jwtOptions.IsValidator && !string.IsNullOrWhiteSpace(jwtOptions.Authority)
            ? jwtOptions.Authority.TrimEnd('/')
            : baseUrl;

        return new Dictionary<string, object>
        {
            ["resource"] = $"{baseUrl}{mcpPath}",
            ["authorization_servers"] = new[] { authServer },
            ["bearer_methods_supported"] = new[] { "header" },
            ["scopes_supported"] = scopesSupported
        };
    }
}
