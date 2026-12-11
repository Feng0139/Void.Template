using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record UnassignRolesFromUserCommand(
    Guid AccountId,
    IReadOnlyList<Guid> RoleIds)
    : ICommand<VoidResponse>;
