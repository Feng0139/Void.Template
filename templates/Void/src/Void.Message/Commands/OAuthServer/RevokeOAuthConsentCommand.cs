using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuthServer;

public sealed record RevokeOAuthConsentCommand(string ClientId) : ICommand<VoidResponse>;
