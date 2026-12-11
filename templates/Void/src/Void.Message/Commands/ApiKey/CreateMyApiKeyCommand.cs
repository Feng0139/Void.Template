using Mediator;
//#if (IncludeTwoFactor)
using Void.Message.Attributes;
//#endif
using Void.Message.Dto.ApiKey;
using Void.Message.Responses;

namespace Void.Message.Commands.ApiKey;

//#if (IncludeTwoFactor)
[RequireTwoFactor]
//#endif
public sealed record CreateMyApiKeyCommand(
    string? Name = null,
    DateTimeOffset? ExpiresAt = null)
    : ICommand<VoidResponse<UserApiKeyCreatedDto>>;
