using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Void.Core.Options;

namespace Void.Api.Authentication.Jwt;

/// <summary>
/// Removes token-issuing endpoints (and optionally the whole JWKS surface) from the
/// application model when this application runs in <c>Validator</c> mode.
/// </summary>
public sealed class TokenIssuingEndpointConvention(JwtOptions options) : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        // In Issuer mode nothing is removed.
        if (options.IsIssuer)
            return;

        foreach (var controller in application.Controllers)
        {
            // The JWKS surface only makes sense when this app is the issuer.
            if (controller.ControllerType.Name == "JwksController")
            {
                controller.Actions.Clear();
                continue;
            }

            if (controller.Attributes.OfType<TokenIssuingEndpointAttribute>().Any())
            {
                controller.Actions.Clear();
                continue;
            }

            var issuingActions = controller.Actions
                .Where(action => action.Attributes.OfType<TokenIssuingEndpointAttribute>().Any())
                .ToList();

            foreach (var action in issuingActions)
                controller.Actions.Remove(action);
        }
    }
}
