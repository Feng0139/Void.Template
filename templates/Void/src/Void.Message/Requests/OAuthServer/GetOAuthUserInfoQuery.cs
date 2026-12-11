using Mediator;
using Void.Message.Dto.OAuthServer;

namespace Void.Message.Requests.OAuthServer;

public sealed record GetOAuthUserInfoQuery : IQuery<OAuthUserInfoResponse>;
