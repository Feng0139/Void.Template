namespace Void.Api.Mcp.Execution;

/// <summary>
/// Wraps an <see cref="IServiceProvider"/> during <c>McpServerTool.Create</c> so containers that
/// treat arbitrary collection wrappers as resolvable services (notably DryIoc's
/// <see cref="IServiceProviderIsService"/> for <c>IReadOnlyList&lt;T&gt;</c>, <c>List&lt;T&gt;</c>,
/// <c>T[]</c>, etc.) do not cause MCP tool input array parameters to be misclassified as DI services
/// and stripped from <c>InputSchema</c>.
/// </summary>
internal sealed class McpToolServiceProvider(IServiceProvider inner) : IServiceProvider, IServiceProviderIsService
{
    private readonly IServiceProviderIsService? _innerIsService = inner.GetService<IServiceProviderIsService>();

    public object? GetService(Type serviceType)
    {
        if (serviceType == typeof(IServiceProviderIsService))
            return this;

        return inner.GetService(serviceType);
    }

    public bool IsService(Type serviceType)
    {
        if (_innerIsService is null)
            return false;

        if (serviceType.IsPrimitive
            || serviceType.IsEnum
            || serviceType.IsValueType
            || serviceType == typeof(string)
            || serviceType.IsArray)
        {
            return false;
        }

        if (serviceType.IsGenericType)
        {
            var definition = serviceType.GetGenericTypeDefinition();
            if (definition == typeof(IEnumerable<>))
                return IsService(serviceType.GetGenericArguments()[0]);

            if (IsBuiltInCollectionOrWrapper(serviceType, definition))
                return false;
        }

        return _innerIsService.IsService(serviceType);
    }

    private static bool IsBuiltInCollectionOrWrapper(Type serviceType, Type genericDefinition)
    {
        if (serviceType.Namespace is "System.Collections"
            or "System.Collections.Generic"
            or "System.Collections.Immutable"
            or "System.Collections.ObjectModel"
            or "System.Collections.Concurrent")
        {
            return true;
        }

        if (genericDefinition == typeof(Lazy<>))
            return true;

        var fullName = genericDefinition.FullName;
        return fullName is not null
               && (fullName.StartsWith("System.Func`", StringComparison.Ordinal)
                   || fullName.StartsWith("System.Tuple`", StringComparison.Ordinal));
    }
}
