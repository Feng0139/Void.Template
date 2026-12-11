using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record UpdateSystemApiKeyRoleDeadlineCommand(
    Guid SystemApiKeyId,
    Guid RoleId,
    DateTimeOffset? Deadline)
    : ICommand<VoidResponse>;
