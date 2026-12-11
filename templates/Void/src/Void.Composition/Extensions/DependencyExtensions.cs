using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Void.Core.DependencyInjection;

namespace Void.Composition.Extensions;

public static class DependencyExtensions
{
    public static IServiceCollection AddDependencies(
        this IServiceCollection services,
        params Assembly[] assemblies)
    {
        foreach (var implementationType in assemblies
                     .SelectMany(assembly => assembly.GetTypes())
                     .Where(type => type is { IsClass: true, IsAbstract: false }
                                    && !type.IsGenericTypeDefinition
                                    && typeof(IDependency).IsAssignableFrom(type)))
        {
            var lifetime = GetLifetime(implementationType);
            var serviceTypes = implementationType
                .GetInterfaces()
                .Where(type => type != typeof(IDependency)
                               && type != typeof(ISingletonDependency)
                               && type != typeof(IScopedDependency)
                               && type != typeof(ITransientDependency)
                               && type != typeof(IDisposable)
                               && type != typeof(IAsyncDisposable))
                .ToArray();

            services.Add(new ServiceDescriptor(
                implementationType,
                implementationType,
                lifetime));

            foreach (var serviceType in serviceTypes)
            {
                // Forward all service interfaces to the concrete registration so a single instance
                // is shared per lifetime regardless of whether resolved by interface or concrete type.
                services.Add(new ServiceDescriptor(
                    serviceType,
                    serviceProvider => serviceProvider.GetRequiredService(implementationType),
                    lifetime));
            }
        }

        return services;
    }

    private static ServiceLifetime GetLifetime(Type implementationType)
    {
        if (typeof(ISingletonDependency).IsAssignableFrom(implementationType))
            return ServiceLifetime.Singleton;

        if (typeof(ITransientDependency).IsAssignableFrom(implementationType))
            return ServiceLifetime.Transient;

        return ServiceLifetime.Scoped;
    }
}