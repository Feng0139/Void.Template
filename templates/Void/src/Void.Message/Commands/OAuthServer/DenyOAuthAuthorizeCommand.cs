using Mediator;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuthServer;

public sealed record DenyOAuthAuthorizeCommand(string RequestId)
    : ICommand<VoidResponse<OAuthAuthorizeDecisionResultDto>>;
