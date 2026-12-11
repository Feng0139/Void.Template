using System.Reflection;
using System.Text.Json;
using ModelContextProtocol.Server;

namespace Void.Api.Mcp.Execution;

/// <summary>
/// Registers <c>[McpServerToolType]</c> methods from assemblies using <see cref="McpToolServiceProvider"/>
/// so tool JSON schemas stay accurate across both Microsoft DI and DryIoc containers.
/// </summary>
internal static class McpToolRegistrar
{
    private const BindingFlags ToolMethodFlags =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    public static void RegisterToolsFromAssembly(
        IServiceCollection services,
        Assembly assembly,
        JsonSerializerOptions serializerOptions)
    {
        foreach (var toolType in assembly.GetTypes())
        {
            if (!toolType.IsDefined(typeof(McpServerToolTypeAttribute), inherit: false))
                continue;

            foreach (var method in toolType.GetMethods(ToolMethodFlags))
            {
                if (!method.IsDefined(typeof(McpServerToolAttribute), inherit: false))
                    continue;

                var capturedType = toolType;
                var capturedMethod = method;

                services.AddSingleton<McpServerTool>(sp =>
                {
                    var options = new McpServerToolCreateOptions
                    {
                        Services = new McpToolServiceProvider(sp),
                        SerializerOptions = serializerOptions
                    };

                    return capturedMethod.IsStatic
                        ? McpServerTool.Create(capturedMethod, target: null, options)
                        : McpServerTool.Create(
                            capturedMethod,
                            request => ActivatorUtilities.CreateInstance(request.Services ?? sp, capturedType),
                            options);
                });
            }
        }
    }
}
