using Void.Message.Dto.Account;

namespace Void.Message.Dto.OAuth;

public sealed record OAuthCallbackResult(
    bool RequiresRegistration,
    string? RegistrationCode,
    string? ExchangeCode,
    AuthTokenDto? Token);
