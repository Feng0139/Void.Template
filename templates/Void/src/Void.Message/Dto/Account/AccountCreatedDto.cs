namespace Void.Message.Dto.Account;

public sealed record AccountCreatedDto(
    AccountSummaryDto Account,
    string? GeneratedPassword);
