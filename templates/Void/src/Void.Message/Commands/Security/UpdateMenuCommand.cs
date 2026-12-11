using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record UpdateMenuCommand(
    Guid Id,
    Guid ParentId,
    MenuType Type,
    string Name,
    string Description,
    string Path,
    string Icon,
    int Sequence,
    SecurityStatus Status)
    : ICommand<VoidResponse<MenuDto>>;
