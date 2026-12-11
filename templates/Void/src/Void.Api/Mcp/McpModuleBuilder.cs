using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Server;
//#if (IncludeRBAC)
using Void.Api.Mcp.Authorization;
//#endif
using Void.Api.Mcp.Errors;
using Void.Api.Mcp.Middlewares;

namespace Void.Api.Mcp;

/// <summary>
/// Fluent builder for registering MCP tool assemblies and pluggable extensions
/// (call middlewares, principal authorizers, exception mappers, next-step providers, JSON options, and server hooks)
/// without modifying core MCP registration code.
/// </summary>
public sealed class McpModuleBuilder
{
    internal List<Assembly> ToolAssemblies { get; } = [];
    internal List<Assembly> ExtensionAssemblies { get; } = [];
    internal List<Action<JsonSerializerOptions>> JsonConfigurators { get; } = [];
    internal List<Action<McpServerOptions>> ServerConfigurators { get; } = [];
    internal List<Action<IMcpServerBuilder>> ServerBuilderConfigurators { get; } = [];
    internal List<Action<AuthorizationPolicyBuilder>> AuthorizationConfigurators { get; } = [];

    public IServiceCollection Services { get; }

    internal McpModuleBuilder(IServiceCollection services)
    {
        Services = services;
    }

    /// <summary>Scans <paramref name="assembly"/> for both <c>[McpServerToolType]</c> tools and MCP extension implementations.</summary>
    public McpModuleBuilder AddFromAssembly(Assembly assembly)
    {
        AddToolsFromAssembly(assembly);
        AddExtensionsFromAssembly(assembly);
        return this;
    }

    /// <summary>Scans <paramref name="assembly"/> for <c>[McpServerToolType]</c> tool classes.</summary>
    public McpModuleBuilder AddToolsFromAssembly(Assembly assembly)
    {
        if (!ToolAssemblies.Contains(assembly))
            ToolAssemblies.Add(assembly);
        return this;
    }

    /// <summary>
    /// Scans <paramref name="assembly"/> for concrete implementations of MCP extension contracts
    /// (<see cref="IMcpToolCallMiddleware"/>, <see cref="IMcpExceptionMapper"/>, <see cref="IMcpNextStepProvider"/>, etc.).
    /// </summary>
    public McpModuleBuilder AddExtensionsFromAssembly(Assembly assembly)
    {
        if (!ExtensionAssemblies.Contains(assembly))
            ExtensionAssemblies.Add(assembly);
        return this;
    }

    public McpModuleBuilder AddCallMiddleware<TMiddleware>()
        where TMiddleware : class, IMcpToolCallMiddleware
    {
        Services.TryAddEnumerable(ServiceDescriptor.Singleton<IMcpToolCallMiddleware, TMiddleware>());
        return this;
    }

//#if (IncludeRBAC)
    public McpModuleBuilder AddPrincipalAuthorizer<TAuthorizer>()
        where TAuthorizer : class, IMcpPrincipalAuthorizer
    {
        Services.TryAddEnumerable(ServiceDescriptor.Singleton<IMcpPrincipalAuthorizer, TAuthorizer>());
        return this;
    }

//#endif
    public McpModuleBuilder AddExceptionMapper<TMapper>()
        where TMapper : class, IMcpExceptionMapper
    {
        Services.TryAddEnumerable(ServiceDescriptor.Singleton<IMcpExceptionMapper, TMapper>());
        return this;
    }

    public McpModuleBuilder AddNextStepProvider<TProvider>()
        where TProvider : class, IMcpNextStepProvider
    {
        Services.TryAddEnumerable(ServiceDescriptor.Singleton<IMcpNextStepProvider, TProvider>());
        return this;
    }

    public McpModuleBuilder ConfigureJsonOptions(Action<JsonSerializerOptions> configure)
    {
        JsonConfigurators.Add(configure);
        return this;
    }

    public McpModuleBuilder ConfigureServer(Action<McpServerOptions> configure)
    {
        ServerConfigurators.Add(configure);
        return this;
    }

    /// <summary>Allows attaching additional MCP SDK capabilities such as Prompts, Resources, or custom filters.</summary>
    public McpModuleBuilder ConfigureServerBuilder(Action<IMcpServerBuilder> configure)
    {
        ServerBuilderConfigurators.Add(configure);
        return this;
    }

    public McpModuleBuilder ConfigureAuthorizationPolicy(Action<AuthorizationPolicyBuilder> configure)
    {
        AuthorizationConfigurators.Add(configure);
        return this;
    }

    internal static void RegisterDiscoveredExtensions(IServiceCollection services, IEnumerable<Assembly> assemblies)
    {
        Type[] extensionContracts =
        [
            typeof(IMcpToolCallMiddleware),
//#if (IncludeRBAC)
            typeof(IMcpPrincipalAuthorizer),
//#endif
            typeof(IMcpExceptionMapper),
            typeof(IMcpNextStepProvider)
        ];

        foreach (var assembly in assemblies.Distinct())
        {
            foreach (var type in assembly.GetTypes())
            {
                if (type is not { IsClass: true, IsAbstract: false } || type.ContainsGenericParameters)
                    continue;

                foreach (var contract in extensionContracts)
                {
                    if (contract.IsAssignableFrom(type))
                        services.TryAddEnumerable(ServiceDescriptor.Singleton(contract, type));
                }
            }
        }
    }
}
