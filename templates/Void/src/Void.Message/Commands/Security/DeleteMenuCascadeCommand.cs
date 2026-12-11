using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record DeleteMenuCascadeCommand(Guid Id) : ICommand<VoidResponse>;
