using Mediator;
using Void.Message.Dto.OAuth;
using Void.Message.Responses;

namespace Void.Message.Requests.OAuth;

public sealed record ResolveOAuthBindingQuery(
    string Provider,
    string ProviderUserId)
    : IQuery<VoidResponse<OAuthBindingIdentityDto>>;
