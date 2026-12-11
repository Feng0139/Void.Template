using Mediator;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Message.Requests.OAuthServer;

public sealed record GetMyOAuthClientsQuery : IQuery<VoidResponse<IReadOnlyList<OAuthClientDto>>>;
