using Mediator;
using Void.Core.Services.Identity;
using Void.Message.Dto.TwoFactor;
using Void.Message.Requests.TwoFactor;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.TwoFactor;

public sealed class GetTwoFactorStatusQueryHandler(ITwoFactorService twoFactorService)
    : IQueryHandler<GetTwoFactorStatusQuery, VoidResponse<TwoFactorStatusDto>>
{
    public async ValueTask<VoidResponse<TwoFactorStatusDto>> Handle(
        GetTwoFactorStatusQuery query, CancellationToken cancellationToken)
    {
        var status = await twoFactorService.GetStatusAsync(cancellationToken);

        return VoidResponse<TwoFactorStatusDto>.Ok(status);
    }
}
