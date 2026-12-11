using Microsoft.AspNetCore.Authentication;

namespace Void.Api.Authentication.ApiKey;

public static class ApiKeyAuthenticationExtensions
{
    public static AuthenticationBuilder AddApiKeyAuthentication(
        this AuthenticationBuilder builder)
    {
        builder.AddScheme<ApiKeyAuthenticationOptions, ApiKeyAuthenticationHandler>(
            ApiKeyDefaults.AuthenticationScheme,
            displayName: "ApiKey",
            configureOptions: _ => { });

        return builder;
    }
}
