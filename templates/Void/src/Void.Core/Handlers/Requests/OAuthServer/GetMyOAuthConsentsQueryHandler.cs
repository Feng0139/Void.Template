using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuthServer;
using Void.Message.Requests.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.OAuthServer;

public sealed class GetMyOAuthConsentsQueryHandler(IOAuthServerService oauthServerService)
    : IQueryHandler<GetMyOAuthConsentsQuery, VoidResponse<IReadOnlyList<OAuthUserConsentDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<OAuthUserConsentDto>>> Handle(
        GetMyOAuthConsentsQuery query, CancellationToken cancellationToken)
    {
        var result = await oauthServerService.GetMyConsentsAsync(cancellationToken);

        return VoidResponse<IReadOnlyList<OAuthUserConsentDto>>.Ok(result);
    }
}
