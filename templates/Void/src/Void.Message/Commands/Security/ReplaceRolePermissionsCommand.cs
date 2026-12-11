using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record ReplaceRolePermissionsCommand(
    Guid RoleId,
    IReadOnlyList<Guid> PermissionIds)
    : ICommand<VoidResponse>;
