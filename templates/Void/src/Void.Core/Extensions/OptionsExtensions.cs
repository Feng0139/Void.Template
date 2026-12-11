using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Void.Core.Extensions;

public static class OptionsExtensions
{
    private const string OptionsSuffix = "Options";

    /// <summary>
    /// Binds (without registering) an options type from its conventional section.
    /// Useful when a value is needed during registration, before the container is built.
    /// </summary>
    public static TOptions BindOptions<TOptions>(IConfiguration configuration)
        where TOptions : class, new()
    {
        var instance = new TOptions();
        configuration.GetSection(GetSectionName(typeof(TOptions))).Bind(instance);
        return instance;
    }

    /// <summary>
    /// Configures an options type via the Options framework, bound from the section derived
    /// from its type name (a trailing "Options" suffix is stripped, so <c>CacheOptions</c>
    /// binds to "Cache"). Consume it by injecting <c>IOptions&lt;TOptions&gt;</c>.
    /// </summary>
    public static IServiceCollection ConfigureOptions<TOptions>(this IServiceCollection services, IConfiguration configuration)
        where TOptions : class
    {
        services.Configure<TOptions>(configuration.GetSection(GetSectionName(typeof(TOptions))));

        return services;
    }

    private static string GetSectionName(Type optionsType)
    {
        var name = optionsType.Name;

        return name.EndsWith(OptionsSuffix, StringComparison.Ordinal) && name.Length > OptionsSuffix.Length ? name[..^OptionsSuffix.Length] : name;
    }
}
