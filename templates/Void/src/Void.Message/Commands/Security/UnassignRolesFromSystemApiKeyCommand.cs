using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record UnassignRolesFromSystemApiKeyCommand(
    Guid SystemApiKeyId,
    IReadOnlyList<Guid> RoleIds)
    : ICommand<VoidResponse>;
