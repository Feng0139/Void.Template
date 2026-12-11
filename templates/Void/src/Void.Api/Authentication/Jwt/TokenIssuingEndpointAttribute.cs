namespace Void.Api.Authentication.Jwt;

/// <summary>
/// Marks an endpoint that issues tokens (login / refresh, etc.). Such endpoints are
/// only registered when the application runs in <c>Jwt:Mode = "Issuer"</c>, and are
/// removed (404) in <c>Validator</c> mode where tokens are issued elsewhere.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class TokenIssuingEndpointAttribute : Attribute
{
}
