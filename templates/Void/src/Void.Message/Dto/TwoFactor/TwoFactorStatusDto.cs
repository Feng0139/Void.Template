namespace Void.Message.Dto.TwoFactor;

public sealed record TwoFactorStatusDto(
    bool IsEnabled,
    DateTimeOffset? EnabledAt,
    int RecoveryCodesRemaining);
