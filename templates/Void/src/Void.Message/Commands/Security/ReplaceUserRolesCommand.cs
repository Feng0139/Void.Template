using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record ReplaceUserRolesCommand(
    Guid AccountId,
    IReadOnlyList<Guid> RoleIds,
    DateTimeOffset? Deadline = null)
    : ICommand<VoidResponse>;
