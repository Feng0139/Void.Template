using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Core.Services.Identity;
using Void.Core.Services.Security;
using Void.Message.Attributes;
using Void.Message.Responses;

namespace Void.Api.Filters;

/// <summary>
/// Enforces RBAC endpoint-level authorization against <see cref="IEndpointAuthorizationService"/>.
/// Exempts <c>[AllowAnonymous]</c>, <c>[SkipPermissionCheck]</c>, System API keys, and active SuperAdmins.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SecurityAttribute() : TypeFilterAttribute(typeof(SecurityAuthorizationFilter));

public sealed class SecurityAuthorizationFilter(
    ICurrentUser currentUser,
    IEndpointAuthorizationService authorizationService,
    IStringLocalizer<ErrorMessages> localizer)
    : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any() || metadata.OfType<SkipPermissionCheckAttribute>().Any())
            return;

        if (!currentUser.IsAuthenticated)
            return;

        if (string.Equals(
                context.HttpContext.User.FindFirstValue("api_key_kind"),
                "System",
                StringComparison.Ordinal))
        {
            return;
        }

        if (currentUser.Id is not { } accountId || accountId == Guid.Empty)
        {
            SetForbidden(context);
            return;
        }

        var routeTemplate = (context.ActionDescriptor as ControllerActionDescriptor)?.AttributeRouteInfo?.Template;
        var requestPath = context.HttpContext.Request.Path.Value ?? string.Empty;
        var method = context.HttpContext.Request.Method;

        var isAllowed = await authorizationService.VerifyPermissionEndpointAsync(
            accountId,
            routeTemplate,
            requestPath,
            method,
            context.HttpContext.RequestAborted);

        if (!isAllowed)
            SetForbidden(context);
    }

    private void SetForbidden(AuthorizationFilterContext context)
    {
        var response = VoidResponse.Fail(localizer.GetError("RBAC_FORBIDDEN"), "RBAC_FORBIDDEN");
        response.TraceId = Activity.Current?.TraceId.ToString();

        context.Result = new ObjectResult(response)
        {
            StatusCode = StatusCodes.Status403Forbidden
        };
    }
}
