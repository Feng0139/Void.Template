using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record ReplacePermissionMenusCommand(
    Guid PermissionId,
    IReadOnlyList<Guid> MenuIds)
    : ICommand<VoidResponse>;
