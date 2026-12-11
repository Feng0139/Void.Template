using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record AssignRolesToSystemApiKeyCommand(
    Guid SystemApiKeyId,
    IReadOnlyList<Guid> RoleIds,
    DateTimeOffset? Deadline = null)
    : ICommand<VoidResponse>;
