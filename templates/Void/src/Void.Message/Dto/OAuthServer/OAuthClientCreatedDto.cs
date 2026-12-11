namespace Void.Message.Dto.OAuthServer;

public sealed record OAuthClientCreatedDto(
    OAuthClientDto Client,
    string? ClientSecret);
