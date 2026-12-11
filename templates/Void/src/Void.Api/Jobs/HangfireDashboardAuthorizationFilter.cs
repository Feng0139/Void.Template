using System.Security.Claims;
using Hangfire.Dashboard;
//#if (EnableApiKey)
using Void.Api.Authentication.ApiKey;
//#endif

namespace Void.Api.Jobs;

/// <summary>
/// Restricts the Hangfire dashboard to JWT-authenticated users whose name is in the configured
/// admin list. API-key principals are explicitly rejected so key display names cannot impersonate admins.
/// </summary>
public sealed class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    private readonly string[] _adminUserNames;

    public HangfireDashboardAuthorizationFilter(string[] adminUserNames)
    {
        _adminUserNames = adminUserNames;
    }

    public bool Authorize(DashboardContext context)
    {
        var http = context.GetHttpContext();
        var user = http.User;

        if (user?.Identity is not { IsAuthenticated: true } identity)
            return false;

//#if (EnableApiKey)
        if (string.Equals(identity.AuthenticationType, ApiKeyDefaults.AuthenticationScheme, StringComparison.Ordinal)
            || user.HasClaim(claim => claim.Type == "api_key_kind"))
            return false;
//#endif

        if (string.IsNullOrWhiteSpace(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub")))
            return false;

        var name = identity.Name
            ?? user.FindFirstValue("preferred_username")
            ?? user.FindFirstValue("name");
        return name is not null && _adminUserNames.Contains(name, StringComparer.OrdinalIgnoreCase);
    }
}
