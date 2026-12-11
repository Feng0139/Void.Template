using Void.Message.Dto.ApiKey;
//#if (EnableOAuthClient)
using Void.Message.Dto.OAuth;
//#endif

namespace Void.Message.Dto.Account;

public sealed record AccountSecurityDto(
    AccountSummaryDto Account,
    int ActiveSessionCount,
    DateTimeOffset? TwoFactorEnabledAt,
    int RecoveryCodesRemaining,
//#if (EnableOAuthClient)
    IReadOnlyList<OAuthBindingDto> OAuthBindings,
//#endif
    IReadOnlyList<UserApiKeyDto> ApiKeys);
