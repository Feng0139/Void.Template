using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
//#if (IncludeRBAC)
using Microsoft.Extensions.DependencyInjection;
//#endif
using Microsoft.Extensions.Localization;
//#if (EnableApiKey)
using Void.Api.Authentication.ApiKey;
//#endif
using Void.Core.Extensions;
using Void.Core.Options;
using Void.Core.Resources;
//#if (IncludeRBAC)
using Void.Core.Services.Security;
//#endif

namespace Void.Api.Extensions;

/// <summary>
/// Minimal endpoints backing the /portal pages. Business logic (register / login) is served by
/// the existing API (<c>POST /api/account/register</c>, <c>POST /api/auth/login</c>); these
/// endpoints only (1) serve the static pages and (2) turn an issued access token into the
/// HttpOnly cookie that the Hangfire dashboard reads.
/// </summary>
public static class PortalEndpoints
{
    /// <summary>Body of <c>POST /portal/session</c>: the access token returned by <c>/api/auth/login</c>.</summary>
    public sealed record SessionRequest(string AccessToken);

    public static IEndpointRouteBuilder MapPortalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapPages(endpoints);
        MapConfig(endpoints);
        MapSession(endpoints);
        MapLogout(endpoints);

        return endpoints;
    }

    private static void MapPages(IEndpointRouteBuilder endpoints)
    {
        // GET /portal -> index.html, GET /portal/denied -> denied.html.
        endpoints.MapGet("/portal", (IWebHostEnvironment env, HttpContext httpContext) => Html(env, httpContext, "index.html"))
            .AllowAnonymous().ExcludeFromDescription();
//#if (IsLocalAuth)
        endpoints.MapGet("/portal/login", (IWebHostEnvironment env, HttpContext httpContext) => Html(env, httpContext, "login.html"))
            .AllowAnonymous().ExcludeFromDescription();
        endpoints.MapGet("/portal/register", (IWebHostEnvironment env, HttpContext httpContext) => Html(env, httpContext, "register.html"))
            .AllowAnonymous().ExcludeFromDescription();
//#endif
        endpoints.MapGet("/portal/denied", (IWebHostEnvironment env, HttpContext httpContext) => Html(env, httpContext, "denied.html"))
            .AllowAnonymous().ExcludeFromDescription();
//#if (EnableOAuthServer)
        endpoints.MapGet("/portal/oauth/authorize", (IWebHostEnvironment env, HttpContext httpContext) => Html(env, httpContext, "oauth-authorize.html", noStore: true))
            .AllowAnonymous().ExcludeFromDescription();
//#endif

        static IResult Html(IWebHostEnvironment env, HttpContext httpContext, string fileName, bool noStore = false)
        {
            if (string.IsNullOrWhiteSpace(env.WebRootPath))
                return Results.NotFound();

            var path = Path.Combine(env.WebRootPath, "portal", fileName);
            if (!File.Exists(path))
                return Results.NotFound();

            httpContext.Response.Headers.CacheControl = noStore ? "no-store" : "no-cache";
            return Results.File(path, "text/html; charset=utf-8");
        }
    }

    private static void MapConfig(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/portal/config", (IConfiguration configuration, HttpContext httpContext) =>
        {
            var scalar = OptionsExtensions.BindOptions<ScalarOptions>(configuration);
            var hangfire = OptionsExtensions.BindOptions<HangfireOptions>(configuration);
            var scalarPath = CombinePath(httpContext.Request.PathBase, "/scalar");
            var hangfirePath = CombinePath(httpContext.Request.PathBase, hangfire.Dashboard.Path);

            httpContext.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new
            {
                scalarPath,
                scalarEnabled = scalar.Enable,
                hangfirePath,
                hangfireEnabled = hangfire.Enable && hangfire.Dashboard.Enable
            });
        })
        .AllowAnonymous()
        .ExcludeFromDescription();
    }

    private static void MapSession(IEndpointRouteBuilder endpoints)
    {
        // Exchanges a valid access token (from /api/auth/login) for the dashboard cookie.
//#if (IncludeRBAC)
        // Granted to JWT-authenticated accounts authorized for GET {Hangfire:Dashboard:Path} (including active SuperAdmin).
        endpoints.MapPost("/portal/session", async (
            [FromBody] SessionRequest request,
            IConfiguration configuration,
            IStringLocalizer<ErrorMessages> localizer,
            TimeProvider timeProvider,
            HttpContext httpContext) =>
        {
            var options = OptionsExtensions.BindOptions<HangfireOptions>(configuration);
            var dashboard = options.Dashboard;

            if (!options.Enable || !dashboard.Enable)
                return Results.NotFound();

            // Require a JWT-authenticated user principal (reject API keys so key names cannot spoof admins).
            var user = httpContext.User;
            var rawAccountId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
            if (user.Identity is not { IsAuthenticated: true }
                || IsApiKeyPrincipal(user)
                || !Guid.TryParse(rawAccountId, out var accountId)
                || accountId == Guid.Empty)
            {
                return Results.Json(
                    new { message = localizer.GetError("AUTH_REQUIRED") },
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var bearerToken = ExtractBearerToken(httpContext.Request.Headers.Authorization.ToString());
            if (string.IsNullOrWhiteSpace(request.AccessToken)
                || string.IsNullOrWhiteSpace(bearerToken)
                || !string.Equals(request.AccessToken, bearerToken, StringComparison.Ordinal))
            {
                return Results.Json(
                    new { message = localizer.GetError("AUTH_REQUIRED") },
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var dashboardPath = SecurityEndpointNormalizer.NormalizeEndpoint(dashboard.Path);
            var authorizationService = httpContext.RequestServices.GetService<IEndpointAuthorizationService>();
            var canRead = authorizationService is not null
                && await authorizationService.VerifyPermissionEndpointAsync(
                    accountId, dashboardPath, dashboardPath, HttpMethods.Get, httpContext.RequestAborted);

            if (!canRead)
            {
                return Results.Json(
                    new { message = localizer.GetError("HANGFIRE_DASHBOARD_FORBIDDEN") },
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var expires = ExtractTokenExpiration(user)
                ?? timeProvider.GetUtcNow().AddMinutes(OptionsExtensions.BindOptions<JwtOptions>(configuration).ExpireMinutes);

            httpContext.Response.Cookies.Append(dashboard.CookieName, bearerToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = CombinePath(httpContext.Request.PathBase, dashboard.Path),
                Expires = expires
            });

            return Results.Ok();
        })
        .AllowAnonymous()
        .ExcludeFromDescription();
//#endif
/*#if (!IncludeRBAC)
        // Only JWT-authenticated accounts whose UserName is in Hangfire:Dashboard:AdminUserNames are granted the cookie.
        endpoints.MapPost("/portal/session", (
            [FromBody] SessionRequest request,
            IConfiguration configuration,
            IStringLocalizer<ErrorMessages> localizer,
            TimeProvider timeProvider,
            HttpContext httpContext) =>
        {
            var options = OptionsExtensions.BindOptions<HangfireOptions>(configuration);
            var dashboard = options.Dashboard;

            if (!options.Enable || !dashboard.Enable)
                return Results.NotFound();

            if (dashboard.AdminUserNames.Length == 0)
            {
                return Results.Json(
                    new { message = localizer.GetError("HANGFIRE_DASHBOARD_NO_ADMIN") },
                    statusCode: StatusCodes.Status403Forbidden);
            }

            // Require a JWT-authenticated user principal (reject API keys so key names cannot spoof admins).
            var user = httpContext.User;
            var identity = user.Identity;
            var userName = identity?.Name;

            if (identity is not { IsAuthenticated: true }
                || IsApiKeyPrincipal(user)
                || string.IsNullOrWhiteSpace(userName)
                || string.IsNullOrWhiteSpace(user.FindFirstValue(ClaimTypes.NameIdentifier)))
            {
                return Results.Json(
                    new { message = localizer.GetError("AUTH_REQUIRED") },
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var bearerToken = ExtractBearerToken(httpContext.Request.Headers.Authorization.ToString());
            if (string.IsNullOrWhiteSpace(request.AccessToken)
                || string.IsNullOrWhiteSpace(bearerToken)
                || !string.Equals(request.AccessToken, bearerToken, StringComparison.Ordinal))
            {
                return Results.Json(
                    new { message = localizer.GetError("AUTH_REQUIRED") },
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            if (!dashboard.AdminUserNames.Contains(userName, StringComparer.OrdinalIgnoreCase))
            {
                return Results.Json(
                    new { message = localizer.GetError("HANGFIRE_DASHBOARD_FORBIDDEN") },
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var expires = ExtractTokenExpiration(user)
                ?? timeProvider.GetUtcNow().AddMinutes(OptionsExtensions.BindOptions<JwtOptions>(configuration).ExpireMinutes);

            httpContext.Response.Cookies.Append(dashboard.CookieName, bearerToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = CombinePath(httpContext.Request.PathBase, dashboard.Path),
                Expires = expires
            });

            return Results.Ok();
        })
        .AllowAnonymous()
        .ExcludeFromDescription();
#endif*/
    }

    private static void MapLogout(IEndpointRouteBuilder endpoints)
    {
        // Clears the dashboard cookie. Path must match the cookie's Path to delete it.
        endpoints.MapPost("/portal/logout", (
            IConfiguration configuration,
            HttpContext httpContext) =>
        {
            var options = OptionsExtensions.BindOptions<HangfireOptions>(configuration);
            var dashboard = options.Dashboard;

            // Delete the cookie under every path it might have been set with. IResponseCookies keys by
            // name (so repeated Delete would collapse), so append raw Set-Cookie headers instead.
            var candidatePaths = new[]
            {
                CombinePath(httpContext.Request.PathBase, dashboard.Path),
                dashboard.Path,
                "/",
                CombinePath(httpContext.Request.PathBase, "/portal"),
                "/portal"
            }
            .Where(path => !string.IsNullOrEmpty(path))
            .Distinct();

            foreach (var path in candidatePaths)
            {
                var header = $"{dashboard.CookieName}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path={path}; httponly; samesite=strict"
                    + (httpContext.Request.IsHttps ? "; secure" : "");
                httpContext.Response.Headers.Append("Set-Cookie", header);
            }

            return Results.Ok();
        })
        .AllowAnonymous()
        .ExcludeFromDescription();
    }

    private static bool IsApiKeyPrincipal(ClaimsPrincipal user)
    {
//#if (EnableApiKey)
        var identity = user.Identity;
        return identity is not null
               && (string.Equals(identity.AuthenticationType, ApiKeyDefaults.AuthenticationScheme, StringComparison.Ordinal)
                   || user.HasClaim(claim => claim.Type == "api_key_kind"));
//#endif
/*#if (!EnableApiKey)
        return false;
#endif*/
    }

    private static DateTimeOffset? ExtractTokenExpiration(ClaimsPrincipal user)
    {
        var exp = user.FindFirstValue("exp");
        return long.TryParse(exp, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
    }

    private static string? ExtractBearerToken(string authorizationHeader)
    {
        const string prefix = "Bearer ";
        return authorizationHeader.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? authorizationHeader[prefix.Length..].Trim()
            : null;
    }

    private static string CombinePath(PathString pathBase, string path)
    {
        var normalized = path.StartsWith('/') ? path : $"/{path}";
        return pathBase.HasValue ? $"{pathBase.Value!.TrimEnd('/')}{normalized}" : normalized;
    }
}
