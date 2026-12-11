using System.Security.Claims;
using Hangfire.Dashboard;
//#if (IncludeRBAC)
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
//#endif
//#if (EnableApiKey)
using Void.Api.Authentication.ApiKey;
//#endif
//#if (IncludeRBAC)
using Void.Core.Services.Security;
//#endif

namespace Void.Api.Jobs;

//#if (IncludeRBAC)
/// <summary>
/// Authorizes Hangfire dashboard requests dynamically through RBAC (<see cref="IEndpointAuthorizationService"/>):
/// active SuperAdmin accounts always have full read/write access; other JWT users require
/// <c>GET {path}</c> to view the dashboard and <c>POST {path}</c> to perform mutating actions.
/// API-key principals are explicitly rejected.
/// </summary>
public sealed class HangfireDashboardAuthorizationFilter(string dashboardPath)
    : IDashboardAsyncAuthorizationFilter
{
    public const string CanWriteItemKey = "Void.Hangfire.CanWrite";

    private readonly string _dashboardPath = SecurityEndpointNormalizer.NormalizeEndpoint(dashboardPath);

    public async Task<bool> AuthorizeAsync(DashboardContext context)
    {
        var http = context.GetHttpContext();
        var user = http.User;

        if (user?.Identity is not { IsAuthenticated: true })
            return false;

        if (DashboardPrincipalGuard.IsApiKey(user))
            return false;

        var rawAccountId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        if (!Guid.TryParse(rawAccountId, out var accountId) || accountId == Guid.Empty)
            return false;

        var authorizationService = http.RequestServices.GetService<IEndpointAuthorizationService>();
        if (authorizationService is null)
            return false;

        if (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method))
        {
            var canRead = await authorizationService.VerifyPermissionEndpointAsync(
                accountId, _dashboardPath, _dashboardPath, HttpMethods.Get, http.RequestAborted);
            if (!canRead)
                return false;

            var canWrite = await authorizationService.VerifyPermissionEndpointAsync(
                accountId, _dashboardPath, _dashboardPath, HttpMethods.Post, http.RequestAborted);
            http.Items[CanWriteItemKey] = canWrite;
            return true;
        }

        var allowed = await authorizationService.VerifyPermissionEndpointAsync(
            accountId, _dashboardPath, _dashboardPath, HttpMethods.Post, http.RequestAborted);
        http.Items[CanWriteItemKey] = allowed;
        return allowed;
    }

    public static bool IsReadOnly(DashboardContext context)
    {
        return !context.GetHttpContext().Items.TryGetValue(CanWriteItemKey, out var value)
               || value is not true;
    }
}
//#endif
/*#if (!IncludeRBAC)
/// <summary>
/// Restricts the Hangfire dashboard to JWT-authenticated users whose name is in the configured
/// admin list when RBAC is disabled. API-key principals are explicitly rejected so key display names cannot impersonate admins.
/// </summary>
public sealed class HangfireDashboardAuthorizationFilter(string[] adminUserNames)
    : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var http = context.GetHttpContext();
        var user = http.User;

        if (user?.Identity is not { IsAuthenticated: true } identity)
            return false;

        if (DashboardPrincipalGuard.IsApiKey(user))
            return false;

        if (string.IsNullOrWhiteSpace(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub")))
            return false;

        var name = identity.Name
            ?? user.FindFirstValue("preferred_username")
            ?? user.FindFirstValue("name");
        return name is not null && adminUserNames.Contains(name, StringComparer.OrdinalIgnoreCase);
    }
}
#endif*/

file static class DashboardPrincipalGuard
{
    public static bool IsApiKey(ClaimsPrincipal user)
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
}
