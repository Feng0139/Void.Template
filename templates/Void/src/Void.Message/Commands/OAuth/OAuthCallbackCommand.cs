using Mediator;
using Void.Message.Dto.OAuth;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuth;

public sealed record OAuthCallbackCommand(
    string Provider,
    string Code,
    string State)
    : ICommand<VoidResponse<OAuthCallbackResult>>;
