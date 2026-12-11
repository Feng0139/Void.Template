using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuth;
using Void.Message.Requests.OAuth;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.OAuth;

public sealed class GetMyOAuthBindingsQueryHandler(IOAuthClientService oauthService)
    : IQueryHandler<GetMyOAuthBindingsQuery, VoidResponse<IReadOnlyList<OAuthBindingDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<OAuthBindingDto>>> Handle(
        GetMyOAuthBindingsQuery query, CancellationToken cancellationToken)
    {
        var bindings = await oauthService.GetMyBindingsAsync(cancellationToken);

        return VoidResponse<IReadOnlyList<OAuthBindingDto>>.Ok(bindings);
    }
}
