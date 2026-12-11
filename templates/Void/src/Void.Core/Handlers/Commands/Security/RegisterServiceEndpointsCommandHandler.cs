using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class RegisterServiceEndpointsCommandHandler(IEndpointService endpointService)
    : ICommandHandler<RegisterServiceEndpointsCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        RegisterServiceEndpointsCommand command, CancellationToken cancellationToken)
    {
        await endpointService.ReplaceServiceEndpointsAsync(
            command.ServiceName, command.Endpoints, cancellationToken);

        return VoidResponse.Ok();
    }
}
