using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuth;
using Void.Message.Requests.OAuth;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.OAuth;

public sealed class ResolveOAuthBindingQueryHandler(IOAuthClientService oauthService)
    : IQueryHandler<ResolveOAuthBindingQuery, VoidResponse<OAuthBindingIdentityDto>>
{
    public async ValueTask<VoidResponse<OAuthBindingIdentityDto>> Handle(
        ResolveOAuthBindingQuery query, CancellationToken cancellationToken)
    {
        var identity = await oauthService.ResolveBindingAsync(
            query.Provider, query.ProviderUserId, cancellationToken);

        return VoidResponse<OAuthBindingIdentityDto>.Ok(identity);
    }
}
