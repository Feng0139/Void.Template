using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Void.Core.Options;
//#if (IsLocalAuth)
using Void.Core.Services.Identity;
//#endif

namespace Void.Api.Authentication.Jwt;

public static class JwtAuthenticationExtensions
{
    public static AuthenticationBuilder AddJwtAuthentication(
        this AuthenticationBuilder builder)
    {
        builder.AddJwtBearer();

        builder.Services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, IServiceProvider>((jwtBearer, options, serviceProvider) =>
            {
                jwtBearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = options.Value.Issuer.TrimEnd('/'),
                    ValidAudience = options.Value.Audience,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                if (options.Value.IsValidator)
                {
                    // Resource-server mode: trust the central identity provider.
                    // Signing keys come from {Authority}/.well-known/openid-configuration (JWKS).
                    // Local signing keys are neither required nor resolved here.
                    if (string.IsNullOrWhiteSpace(options.Value.Authority))
                        throw new InvalidOperationException(
                            "Jwt:Authority must be configured when Jwt:Mode is 'Validator'.");

                    jwtBearer.Authority = options.Value.Authority;
                    jwtBearer.RequireHttpsMetadata = options.Value.RequireHttpsMetadata;
                }
//#if (IsLocalAuth)
                else
                {
                    // Issuer mode: validate tokens signed by this application with its own key.
                    var signingKeyProvider = serviceProvider.GetRequiredService<ISigningKeyProvider>();
                    jwtBearer.TokenValidationParameters.IssuerSigningKey = signingKeyProvider.SecurityKey;
                    jwtBearer.TokenValidationParameters.ValidAlgorithms = [signingKeyProvider.Algorithm];
                }
//#endif
/*#if (IsRemoteAuth)
                else
                {
                    throw new InvalidOperationException(
                        "Remote auth mode requires Jwt:Mode to be 'Validator'.");
                }
#endif*/

                // Browser dashboard access: when the request targets the Hangfire dashboard and
                // carries no Authorization header, read the token from the configured cookie.
                // API clients (with a Bearer header) are unaffected.
                var hangfireOptions = serviceProvider.GetRequiredService<IOptions<HangfireOptions>>().Value;
                jwtBearer.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var dashboardPath = hangfireOptions.Dashboard.Path;
                        if (string.IsNullOrEmpty(context.Request.Headers.Authorization)
                            && context.Request.Path.StartsWithSegments(dashboardPath)
                            && context.Request.Cookies.TryGetValue(hangfireOptions.Dashboard.CookieName, out var cookieToken))
                        {
                            context.Token = cookieToken;
                        }

                        return Task.CompletedTask;
                    }
                };
            });

        return builder;
    }
}
