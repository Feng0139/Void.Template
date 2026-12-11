namespace Void.Message.Dto.Account;

public sealed record UserAccountDto(
    Guid Id,
    string UserName,
    string? Email,
    DateTimeOffset CreatedAt);
