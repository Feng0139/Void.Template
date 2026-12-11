using Mediator;
using Void.Message.Dto.OAuth;
using Void.Message.Enum.Identity;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuth;

public sealed record OAuthAuthorizeCommand(
    string Provider,
    OAuthFlow Flow)
    : ICommand<VoidResponse<OAuthAuthorizationResult>>;
