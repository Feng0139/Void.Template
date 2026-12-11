using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
//#if (IsLocalAuth)
using Microsoft.Extensions.Options;
using Void.Core.Cryptography;
using Void.Core.Cryptography.Encryption;
using Void.Core.Cryptography.PasswordHashing;
using Void.Core.Cryptography.Signing;
//#endif
using Void.Core.Extensions;
using Void.Core.Middlewares.Logging;
//#if (IncludeTwoFactor)
using Void.Core.Middlewares.TwoFactor;
//#endif
using Void.Core.Middlewares.UnitOfWork;
using Void.Core.Middlewares.UnifyResponse;
using Void.Core.Middlewares.Validation;
using Void.Core.Options;
using Void.Core.Persistence.Db;
using Void.Core.Persistence.Repositories;
using Void.Core.Services.Identity;
/*#if (EnableRbacClient)
using Void.Core.Services.Security;
#endif*/

namespace Void.Core.DependencyInjection;

public static class CoreModule
{
    public static IServiceCollection AddCore(this IServiceCollection services, IConfiguration configuration)
    {
        // Ensure IConfiguration is injectable so settings resolve in any host.
        services.TryAddSingleton(configuration);

        services
            .ConfigureAppOptions(configuration)
            .AddPersistence(configuration)
            .AddIdentity(configuration)
            .AddLocalizationSupport()
            .AddValidation()
            .AddMediatorPipeline();

        return services;
    }

    /// <summary>Configures all options types via the Options framework.</summary>
    private static IServiceCollection ConfigureAppOptions(this IServiceCollection services, IConfiguration configuration)
    {
        return services
            .ConfigureOptions<JwtOptions>(configuration)
//#if (IsLocalAuth)
            .ConfigureOptions<CryptoOptions>(configuration)
//#endif
            .ConfigureOptions<CacheOptions>(configuration)
//#if (EnableApiKey)
            .ConfigureOptions<ApiKeyOptions>(configuration)
//#endif
//#if (IncludeRBAC)
            .ConfigureOptions<SecurityOptions>(configuration)
//#endif
//#if (EnableAnyOAuth)
            .ConfigureOptions<OAuthOptions>(configuration)
//#endif
//#if (EnableTwoFactorCenter)
            .ConfigureOptions<TwoFactorOptions>(configuration)
//#endif
//#if (IncludeMcp)
            .ConfigureOptions<McpOptions>(configuration)
//#endif
            .ConfigureOptions<ScalarOptions>(configuration)
            .ConfigureOptions<HangfireOptions>(configuration)
            .ConfigureOptions<HttpClientOptions>(configuration);
    }

    /// <summary>DbContext, unit of work and repositories.</summary>
    private static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<VoidDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Default")));

        services.AddScoped<IUnitOfWork>(serviceProvider =>
            serviceProvider.GetRequiredService<VoidDbContext>());

        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

        return services;
    }

    /// <summary>Clock and JWT signing keys (signing keys only when this app issues tokens).</summary>
    private static IServiceCollection AddIdentity(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);

//#if (IsLocalAuth)
        services.AddSingleton<IPasswordHashAlgorithm, Pbkdf2Sha256PasswordHashAlgorithm>();
        services.AddSingleton<IPasswordHashAlgorithm, Pbkdf2Sha512PasswordHashAlgorithm>();
        services.AddSingleton<IActiveAlgorithmRegistry<IPasswordHashAlgorithm>>(serviceProvider =>
        {
            var algorithms = serviceProvider.GetServices<IPasswordHashAlgorithm>();
            var activeAlgorithm = serviceProvider
                .GetRequiredService<IOptions<CryptoOptions>>()
                .Value.PasswordHashing.ActiveAlgorithm;
            return new ActiveAlgorithmRegistry<IPasswordHashAlgorithm>(algorithms, activeAlgorithm);
        });

        services.AddSingleton<IEncryptionAlgorithm, AesGcmEncryptionAlgorithm>();
        services.AddSingleton<IAlgorithmRegistry<IEncryptionAlgorithm>>(serviceProvider =>
            new AlgorithmRegistry<IEncryptionAlgorithm>(
                serviceProvider.GetServices<IEncryptionAlgorithm>()));
        services.AddSingleton<ISecretEncryptor, SecretEncryptor>();

        // Signing keys are only needed when this application issues tokens.
        // In Validator mode keys come from the central IdP via JWKS, so this is the one
        // registration that is conditional on mode.
        var jwtOptions = OptionsExtensions.BindOptions<JwtOptions>(configuration);
        if (jwtOptions.IsIssuer)
        {
            services.AddSingleton<ISigningAlgorithmHandler, RsaSha256SigningHandler>();
            services.AddSingleton<ISigningAlgorithmHandler, EcdsaSha256SigningHandler>();
            services.AddSingleton<ISigningAlgorithmHandler, HmacSha256SigningHandler>();
            services.AddSingleton<IAlgorithmRegistry<ISigningAlgorithmHandler>>(serviceProvider =>
                new AlgorithmRegistry<ISigningAlgorithmHandler>(serviceProvider.GetServices<ISigningAlgorithmHandler>()));
            services.AddSingleton<ISigningKeyProvider, SigningKeyProvider>();
        }
//#endif
/*#if (EnableRbacClient)
        services.AddScoped<IEndpointAuthorizationService, RemoteSecurityService>();
#endif*/

        return services;
    }

    /// <summary>Localization services (resolves IStringLocalizer from the shared resources).</summary>
    private static IServiceCollection AddLocalizationSupport(this IServiceCollection services)
    {
        services.AddLocalization();

        return services;
    }

    /// <summary>FluentValidation validators from the core assembly.</summary>
    private static IServiceCollection AddValidation(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<VoidDbContext>();

        return services;
    }

    /// <summary>Mediator with the ordered pipeline behaviors.</summary>
    private static IServiceCollection AddMediatorPipeline(this IServiceCollection services)
    {
        services.AddMediator(options =>
        {
            options.ServiceLifetime = ServiceLifetime.Scoped;
            options.PipelineBehaviors =
            [
                typeof(LoggingBehavior<,>),
                typeof(ValidationBehavior<,>),
//#if (IncludeTwoFactor)
                typeof(TwoFactorBehavior<,>),
//#endif
                typeof(UnifyResponseBehavior<,>),
                typeof(UnitOfWorkBehavior<,>)
            ];
        });

        return services;
    }
}