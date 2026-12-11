namespace Void.Message.Dto.TwoFactor;

public sealed record TwoFactorSetupDto(
    string ManualEntryKey,
    string OtpAuthUri,
    DateTimeOffset ExpiresAt);
