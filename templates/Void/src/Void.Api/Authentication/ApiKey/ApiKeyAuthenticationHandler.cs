using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Void.Message.Enum.ApiKey;

namespace Void.Api.Authentication.ApiKey;

public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<ApiKeyAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IApiKeyService apiKeyService)
    : AuthenticationHandler<ApiKeyAuthenticationOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var apiKey = Request.Headers[ApiKeyDefaults.HeaderName].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(apiKey))
            return AuthenticateResult.NoResult();

        var identity = await apiKeyService.ResolveAsync(apiKey, Context.RequestAborted);

        if (identity is null)
            return AuthenticateResult.Fail("Invalid API key");

        var claims = BuildClaims(identity);
        var claimsIdentity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(claimsIdentity), Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }

    private static IEnumerable<Claim> BuildClaims(ApiKeyIdentity identity)
    {
        yield return new Claim("api_key_kind", identity.Kind.ToString());
        yield return new Claim("api_key_id", identity.KeyId.ToString());

        if (identity.Kind == ApiKeyKind.User && identity.AccountId is { } accountId)
        {
            // Authenticates as the owning user, so ICurrentUser resolves the account.
            yield return new Claim(ClaimTypes.NameIdentifier, accountId.ToString());
            yield return new Claim(ClaimTypes.Name, identity.Name);
        }
        else
        {
            // System key: a non-user (machine) principal; no user identity.
            yield return new Claim(ClaimTypes.Name, identity.Name);
        }
    }
}
