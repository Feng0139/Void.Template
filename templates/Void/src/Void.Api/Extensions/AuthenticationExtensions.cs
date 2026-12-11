using Microsoft.AspNetCore.Authentication.JwtBearer;
//#if (EnableApiKey)
using Void.Api.Authentication;
using Void.Api.Authentication.ApiKey;
using Void.Message.Enum.ApiKey;
//#endif
using Void.Api.Authentication.Jwt;

namespace Void.Api.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddApiAuthentication(
        this IServiceCollection services)
    {
//#if (EnableApiKey)
//#if (EnableApiKeyCenter)
        services.AddScoped<IApiKeyService, ApiKeyService>();
//#endif
/*#if (EnableApiKeyClient)
        services.AddScoped<IApiKeyService, RemoteApiKeyService>();
#endif*/

        services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = ApiAuthenticationDefaults.SmartScheme;
                options.DefaultAuthenticateScheme = ApiAuthenticationDefaults.SmartScheme;
                options.DefaultChallengeScheme = ApiAuthenticationDefaults.SmartScheme;
            })
            .AddJwtAuthentication()
            .AddApiKeyAuthentication()
            .AddPolicyScheme(
                ApiAuthenticationDefaults.SmartScheme,
                "JWT or API Key",
                options =>
                {
                    options.ForwardDefaultSelector = context =>
                        context.Request.Headers.ContainsKey(ApiKeyDefaults.HeaderName)
                            ? ApiKeyDefaults.AuthenticationScheme
                            : JwtBearerDefaults.AuthenticationScheme;
                });

        services.AddAuthorizationBuilder()
            .AddPolicy(ApiAuthenticationDefaults.SystemApiKeyPolicy, policy =>
            {
                policy.AddAuthenticationSchemes(ApiKeyDefaults.AuthenticationScheme);
                policy.RequireAuthenticatedUser();
                policy.RequireClaim("api_key_kind", nameof(ApiKeyKind.System));
            });
//#endif
/*#if (!EnableApiKey)
        services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtAuthentication();

        services.AddAuthorization();
#endif*/

        return services;
    }

    public static IApplicationBuilder UseApiAuthentication(
        this IApplicationBuilder app)
    {
        app.UseAuthentication();
        app.UseAuthorization();

        return app;
    }
}
