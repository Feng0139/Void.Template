using FluentValidation;
using Mediator;

namespace Void.Core.Middlewares.Validation;

public sealed class ValidationBehavior<TMessage, TResponse>(
    IEnumerable<IValidator<TMessage>> validators)
    : IPipelineBehavior<TMessage, TResponse> where TMessage : IMessage
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        var validatorList = validators.ToArray();

        if (validatorList.Length > 0)
        {
            var context = new FluentValidation.ValidationContext<TMessage>(message);

            var results = await Task.WhenAll(
                validatorList.Select(validator => validator.ValidateAsync(context, cancellationToken)));

            var failures = results
                .SelectMany(result => result.Errors)
                .Where(failure => failure is not null)
                .ToArray();

            if (failures.Length > 0)
                throw new ValidationException(failures);
        }

        return await next(message, cancellationToken);
    }
}