using System.Security.Claims;
using Void.Core.Services.Identity;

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
}
