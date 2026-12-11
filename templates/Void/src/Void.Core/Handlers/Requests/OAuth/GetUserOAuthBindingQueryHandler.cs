using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuth;
using Void.Message.Requests.OAuth;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.OAuth;

public sealed class GetUserOAuthBindingQueryHandler(IOAuthClientService oauthService)
    : IQueryHandler<GetUserOAuthBindingQuery, VoidResponse<OAuthBindingIdentityDto>>
{
    public async ValueTask<VoidResponse<OAuthBindingIdentityDto>> Handle(
        GetUserOAuthBindingQuery query, CancellationToken cancellationToken)
    {
        var identity = await oauthService.GetUserBindingAsync(
            query.AccountId, query.Provider, cancellationToken);

        return VoidResponse<OAuthBindingIdentityDto>.Ok(identity);
    }
}
