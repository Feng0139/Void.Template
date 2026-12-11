namespace Void.Message.Dto.Account;

public sealed record RevokeAccountSessionsResultDto(
    Guid AccountId,
    int RevokedSessionCount);
