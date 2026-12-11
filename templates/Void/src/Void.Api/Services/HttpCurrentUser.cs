using System.Security.Claims;
using Void.Core.Services.Identity;
//#if (IncludeTwoFactor)
using Void.Message.Constants.Identity;
//#endif

namespace Void.Api.Services;

public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid? Id
    {
        get
        {
            var user = httpContextAccessor.HttpContext?.User;
            var rawId = user?.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? user?.FindFirstValue("sub");

            return Guid.TryParse(rawId, out var accountId) ? accountId : null;
        }
    }

    public string? UserName
    {
        get
        {
            var user = httpContextAccessor.HttpContext?.User;
            return user?.Identity?.Name
                ?? user?.FindFirstValue("preferred_username")
                ?? user?.FindFirstValue("name");
        }
    }

    public IReadOnlyList<string> Scopes =>
        (httpContextAccessor.HttpContext?.User.FindFirstValue("scope") ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public bool IsAuthenticated =>
        httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true;
//#if (IncludeTwoFactor)

    public bool IsTwoFactorEnabled =>
        string.Equals(
            httpContextAccessor.HttpContext?.User.FindFirstValue(TwoFactorClaimTypes.TwoFactorEnabled),
            "true",
            StringComparison.OrdinalIgnoreCase);

    public bool IsTwoFactorAuthenticated =>
        httpContextAccessor.HttpContext?.User.FindAll(TwoFactorClaimTypes.Amr)
            .Any(claim => string.Equals(claim.Value, TwoFactorClaimTypes.MfaMethod, StringComparison.OrdinalIgnoreCase)) == true;
//#endif
}
