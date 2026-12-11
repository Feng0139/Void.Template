using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record DeletePermissionCascadeCommand(Guid Id) : ICommand<VoidResponse>;
