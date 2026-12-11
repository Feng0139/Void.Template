using System.Text.Json.Serialization;

namespace Void.Message.Dto.OAuthServer;

public sealed record OAuthUserInfoResponse(
    [property: JsonPropertyName("sub")] string Sub,
    [property: JsonPropertyName("preferred_username")] [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PreferredUsername = null,
    [property: JsonPropertyName("email")] [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Email = null,
    [property: JsonPropertyName("email_verified")] [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? EmailVerified = null);
