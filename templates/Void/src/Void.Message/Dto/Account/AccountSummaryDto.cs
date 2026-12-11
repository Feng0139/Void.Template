using Void.Message.Enum.Account;

namespace Void.Message.Dto.Account;

public sealed record AccountSummaryDto(
    Guid Id,
    string UserName,
    string? Email,
    AccountStatus Status,
    bool TwoFactorEnabled,
    bool IsBootstrapSuperAdmin,
    IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
