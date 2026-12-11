using Mediator;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Message.Requests.OAuthServer;

public sealed record GetMyOAuthClientByIdQuery(Guid Id) : IQuery<VoidResponse<OAuthClientDto>>;
