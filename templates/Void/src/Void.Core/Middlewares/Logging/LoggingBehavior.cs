using System.Diagnostics;
using Mediator;
using Microsoft.Extensions.Logging;

namespace Void.Core.Middlewares.Logging;

public sealed class LoggingBehavior<TMessage, TResponse>(
    ILogger<LoggingBehavior<TMessage, TResponse>> logger)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IMessage
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        var messageType = typeof(TMessage).Name;
        var stopwatch = Stopwatch.StartNew();

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Handling {MessageType}: {@Message}",
                messageType,
                LogSanitizer.Sanitize(message));
        }

        try
        {
            var response = await next(message, cancellationToken);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Handled {MessageType} in {ElapsedMilliseconds}ms: {@Response}",
                    messageType,
                    stopwatch.ElapsedMilliseconds,
                    LogSanitizer.Sanitize(response));
            }

            return response;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Failed {MessageType} after {ElapsedMilliseconds}ms",
                messageType,
                stopwatch.ElapsedMilliseconds);

            throw;
        }
    }
}
