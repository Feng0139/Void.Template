using Mediator;
using Void.Message.Dto.OAuth;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuth;

public sealed record GetOAuthProviderTokenCommand(
    Guid AccountId,
    string Provider,
    bool ForceRefresh = false)
    : ICommand<VoidResponse<OAuthProviderTokenDto>>;
