using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Message.Requests.Security;

public sealed record GetRoleConflictMatrixListQuery(Guid? RoleId = null) : IQuery<VoidResponse<IReadOnlyList<RoleConflictMatrixDto>>>;
