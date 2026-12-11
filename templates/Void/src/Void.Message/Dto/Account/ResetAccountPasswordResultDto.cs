namespace Void.Message.Dto.Account;

public sealed record ResetAccountPasswordResultDto(
    Guid AccountId,
    string? GeneratedPassword,
    int RevokedSessionCount);
