using Mediator;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Message.Requests.OAuthServer;

public sealed record GetMyOAuthConsentsQuery : IQuery<VoidResponse<IReadOnlyList<OAuthUserConsentDto>>>;
