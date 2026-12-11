namespace Void.Message.Dto.ApiKey;

/// <summary>
/// Returned only once upon creation. <see cref="ApiKey"/> is never persisted in plain text.
/// </summary>
public sealed record SystemApiKeyCreatedDto(
    SystemApiKeyDto Key,
    string ApiKey);
