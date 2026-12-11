using Mediator;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuthServer;

public sealed record ApproveOAuthAuthorizeCommand(
    string RequestId,
    IReadOnlyList<string>? GrantedScopes = null)
    : ICommand<VoidResponse<OAuthAuthorizeDecisionResultDto>>;
