using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;
using Void.Message.Responses;

namespace Void.Message.Requests.Security;

public sealed record GetPermissionListQuery(SecurityStatus? Status = null) : IQuery<VoidResponse<IReadOnlyList<PermissionDto>>>;
