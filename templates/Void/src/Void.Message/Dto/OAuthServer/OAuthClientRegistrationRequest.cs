using System.Text.Json.Serialization;

namespace Void.Message.Dto.OAuthServer;

public sealed record OAuthClientRegistrationRequest(
    [property: JsonPropertyName("client_name")] string? ClientName = null,
    [property: JsonPropertyName("redirect_uris")] string[]? RedirectUris = null,
    [property: JsonPropertyName("grant_types")] string[]? GrantTypes = null,
    [property: JsonPropertyName("response_types")] string[]? ResponseTypes = null,
    [property: JsonPropertyName("token_endpoint_auth_method")] string? TokenEndpointAuthMethod = null,
    [property: JsonPropertyName("scope")] string? Scope = null,
    [property: JsonPropertyName("client_uri")] string? ClientUri = null,
    [property: JsonPropertyName("logo_uri")] string? LogoUri = null);
