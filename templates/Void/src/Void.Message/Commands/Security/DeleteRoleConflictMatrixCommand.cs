using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record DeleteRoleConflictMatrixCommand(Guid Id) : ICommand<VoidResponse>;
