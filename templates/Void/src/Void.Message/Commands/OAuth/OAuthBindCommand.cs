using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuth;

public sealed record OAuthBindCommand(
    string Provider,
    string Code,
    string State)
    : ICommand<VoidResponse>;
