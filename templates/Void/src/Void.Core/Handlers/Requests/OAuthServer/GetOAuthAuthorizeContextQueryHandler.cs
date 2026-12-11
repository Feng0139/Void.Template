using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuthServer;
using Void.Message.Requests.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.OAuthServer;

public sealed class GetOAuthAuthorizeContextQueryHandler(IOAuthServerService oauthServerService)
    : IQueryHandler<GetOAuthAuthorizeContextQuery, VoidResponse<OAuthAuthorizeContextDto>>
{
    public async ValueTask<VoidResponse<OAuthAuthorizeContextDto>> Handle(
        GetOAuthAuthorizeContextQuery query, CancellationToken cancellationToken)
    {
        var result = await oauthServerService.GetAuthorizeContextAsync(query, cancellationToken);

        return VoidResponse<OAuthAuthorizeContextDto>.Ok(result);
    }
}
