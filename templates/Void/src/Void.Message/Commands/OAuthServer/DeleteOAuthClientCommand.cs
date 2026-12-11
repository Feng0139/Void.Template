using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuthServer;

public sealed record DeleteOAuthClientCommand(Guid Id) : ICommand<VoidResponse>;
