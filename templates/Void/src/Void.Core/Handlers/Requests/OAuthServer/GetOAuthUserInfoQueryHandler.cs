using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuthServer;
using Void.Message.Requests.OAuthServer;

namespace Void.Core.Handlers.Requests.OAuthServer;

public sealed class GetOAuthUserInfoQueryHandler(IOAuthServerService oauthServerService)
    : IQueryHandler<GetOAuthUserInfoQuery, OAuthUserInfoResponse>
{
    public async ValueTask<OAuthUserInfoResponse> Handle(
        GetOAuthUserInfoQuery query, CancellationToken cancellationToken)
    {
        return await oauthServerService.GetUserInfoAsync(query, cancellationToken);
    }
}
