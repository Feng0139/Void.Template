namespace Void.Message.Dto.OAuthServer;

public sealed record OAuthClientSecretDto(
    string ClientId,
    string ClientSecret);
