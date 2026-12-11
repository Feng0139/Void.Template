using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record RegisterServiceEndpointsCommand(
    string ServiceName,
    IReadOnlyList<ServiceEndpointItem> Endpoints)
    : ICommand<VoidResponse>;
