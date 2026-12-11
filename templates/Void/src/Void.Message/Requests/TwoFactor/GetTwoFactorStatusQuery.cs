using Mediator;
using Void.Message.Dto.TwoFactor;
using Void.Message.Responses;

namespace Void.Message.Requests.TwoFactor;

public sealed record GetTwoFactorStatusQuery : IQuery<VoidResponse<TwoFactorStatusDto>>;
