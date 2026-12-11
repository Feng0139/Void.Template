using Mediator;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuthServer;

public sealed record RotateOAuthClientSecretCommand(Guid Id)
    : ICommand<VoidResponse<OAuthClientSecretDto>>;
