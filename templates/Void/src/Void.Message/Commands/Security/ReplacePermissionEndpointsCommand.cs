using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record ReplacePermissionEndpointsCommand(
    Guid PermissionId,
    IReadOnlyList<PermissionEndpointItem> Endpoints)
    : ICommand<VoidResponse>;
