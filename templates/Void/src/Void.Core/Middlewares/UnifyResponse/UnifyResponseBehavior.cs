using System.Diagnostics;
using Mediator;
using Void.Message.Responses;

namespace Void.Core.Middlewares.UnifyResponse;

public sealed class UnifyResponseBehavior<TMessage, TResponse>
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IMessage
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        var response = await next(message, cancellationToken);

        if (response is VoidResponse apiResponse)
        {
            if (string.IsNullOrWhiteSpace(apiResponse.Message))
                apiResponse.Message = apiResponse.Success ? "ok" : "error";

            apiResponse.TraceId ??= Activity.Current?.TraceId.ToString();
        }

        return response;
    }
}
