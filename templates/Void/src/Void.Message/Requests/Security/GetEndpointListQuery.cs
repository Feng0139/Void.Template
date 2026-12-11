using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Message.Requests.Security;

public sealed record GetEndpointListQuery(string? ServiceName = null)
    : IQuery<VoidResponse<IReadOnlyList<EndpointDto>>>;
