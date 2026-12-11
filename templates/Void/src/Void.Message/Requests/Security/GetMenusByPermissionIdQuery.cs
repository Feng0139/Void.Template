using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Message.Requests.Security;

public sealed record GetMenusByPermissionIdQuery(Guid PermissionId) : IQuery<VoidResponse<IReadOnlyList<MenuDto>>>;
