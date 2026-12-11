namespace Void.Message.Dto.OAuth;

public sealed record OAuthBindingIdentityDto(
    Guid AccountId,
    string Provider,
    string ProviderUserId,
    string? DisplayName,
    string? Email,
    string? Scope,
    string? ExtraData);
