using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
//#if (IncludeMcp)
using Void.Api.Mcp;
//#endif
using Void.Core.Caching.Identity;
using Void.Core.Options;
//#if (IsLocalAuth)
using System.IdentityModel.Tokens.Jwt;
using Void.Core.Services.Identity;
//#endif
using JwtClaimNames = Microsoft.IdentityModel.JsonWebTokens.JwtRegisteredClaimNames;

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
                    // Issuer mode: validate tokens signed by any active or verify-only key in the key ring,
                    // binding each kid strictly to its configured algorithm to prevent algorithm confusion.
                    var signingKeyProvider = serviceProvider.GetRequiredService<ISigningKeyProvider>();
                    jwtBearer.TokenValidationParameters.IssuerSigningKeys = signingKeyProvider.ValidationKeys;
                    jwtBearer.TokenValidationParameters.ValidAlgorithms = signingKeyProvider.ValidAlgorithms;
                    jwtBearer.TokenValidationParameters.IssuerSigningKeyResolver = (_, securityToken, kid, _) =>
                    {
                        var tokenAlgorithm = securityToken switch
                        {
                            JsonWebToken jsonWebToken => jsonWebToken.Alg,
                            JwtSecurityToken jwtSecurityToken => jwtSecurityToken.Header.Alg,
                            _ => null
                        };

                        return signingKeyProvider.ResolveValidationKeys(kid, tokenAlgorithm);
                    };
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
//#if (IncludeMcp)
                var mcpOptions = serviceProvider.GetRequiredService<IOptions<McpOptions>>().Value;
//#endif
                jwtBearer.Events = new JwtBearerEvents
                {
//#if (IncludeMcp)
                    OnChallenge = context =>
                    {
                        if (mcpOptions.Enable && !context.Response.HasStarted)
                        {
                            var mcpPath = McpExtensions.NormalizeMcpPath(mcpOptions);
                            if (context.Request.Path.StartsWithSegments(mcpPath))
                            {
                                context.HandleResponse();
                                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                                context.Response.Headers.WWWAuthenticate = McpExtensions.BuildWwwAuthenticateHeader(
                                    context.Request, mcpOptions, context.Error, context.ErrorDescription);
                            }
                        }

                        return Task.CompletedTask;
                    },
//#endif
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
                    },
                    OnTokenValidated = async context =>
                    {
                        var revocationStore = context.HttpContext.RequestServices.GetService<ITokenRevocationStore>();
                        if (revocationStore is null || context.Principal is null)
                            return;

                        var subject = context.Principal.FindFirstValue(ClaimTypes.NameIdentifier)
                                      ?? context.Principal.FindFirstValue(JwtClaimNames.Sub);
                        if (!Guid.TryParse(subject, out var accountId) || accountId == Guid.Empty)
                            return;

                        var issuedAtUnixMs = ResolveTokenIssuedAtUnixMs(context.Principal, context.SecurityToken);
                        if (!issuedAtUnixMs.HasValue)
                            return;

                        if (await revocationStore.IsTokenRevokedAsync(
                                accountId, issuedAtUnixMs.Value, context.HttpContext.RequestAborted))
                        {
                            context.Fail("TOKEN_REVOKED");
                        }
                    }
                };
            });

        return builder;
    }

    private static long? ResolveTokenIssuedAtUnixMs(ClaimsPrincipal principal, SecurityToken? securityToken)
    {
        var authTs = principal.FindFirstValue(TokenRevocationStore.IssuedAtMillisecondsClaim);
        if (long.TryParse(authTs, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedMs))
            return parsedMs;

        var iat = principal.FindFirstValue(JwtClaimNames.Iat);
        if (long.TryParse(iat, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedSec))
            return parsedSec * 1000L;

        if (securityToken is not null && securityToken.ValidFrom > DateTime.MinValue)
        {
            var utc = DateTime.SpecifyKind(securityToken.ValidFrom, DateTimeKind.Utc);
            return new DateTimeOffset(utc).ToUnixTimeMilliseconds();
        }

        return null;
    }
}
