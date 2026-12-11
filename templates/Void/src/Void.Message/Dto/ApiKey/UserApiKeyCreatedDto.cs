namespace Void.Message.Dto.ApiKey;

/// <summary>
/// Returned only once upon creation. <see cref="ApiKey"/> is never persisted in plain text.
/// </summary>
public sealed record UserApiKeyCreatedDto(
    UserApiKeyDto Key,
    string ApiKey);
