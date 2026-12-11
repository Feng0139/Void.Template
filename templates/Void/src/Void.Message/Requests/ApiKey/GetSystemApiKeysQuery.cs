using Mediator;
using Void.Message.Dto.ApiKey;
using Void.Message.Responses;

namespace Void.Message.Requests.ApiKey;

public sealed record GetSystemApiKeysQuery(bool IncludeRevoked = false)
    : IQuery<VoidResponse<IReadOnlyList<SystemApiKeyDto>>>;
