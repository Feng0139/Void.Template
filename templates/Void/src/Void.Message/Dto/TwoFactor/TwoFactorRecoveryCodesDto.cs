namespace Void.Message.Dto.TwoFactor;

public sealed record TwoFactorRecoveryCodesDto(
    IReadOnlyList<string> RecoveryCodes);
