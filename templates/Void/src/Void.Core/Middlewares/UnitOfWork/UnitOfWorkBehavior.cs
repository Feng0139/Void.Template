using System.Reflection;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Npgsql;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Persistence.Db;
using Void.Core.Resources;
using Void.Message.Attributes;

namespace Void.Core.Middlewares.UnitOfWork;

public sealed class UnitOfWorkBehavior<TMessage, TResponse>(
    IUnitOfWork unitOfWork,
    IUnitOfWorkExecutionContext executionContext,
    IStringLocalizer<ErrorMessages> localizer)
    : IPipelineBehavior<TMessage, TResponse> where TMessage : IMessage
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        // Mediator pipeline behaviors only wrap Send (Commands/Queries/Requests), not Publish (INotification).
        if (message is not IBaseCommand)
            return await next(message, cancellationToken);

        var frame = executionContext.Enter(
            message,
            unitOfWork.HasActiveTransaction);

        var transactionStarted = false;
        var committed = false;
        TResponse response;

        try
        {
            if (frame.OwnsTransaction)
            {
                await BeginTransactionAsync(message, cancellationToken);
                transactionStarted = true;
            }

            response = await next(message, cancellationToken);

            if (frame.IsOutermost)
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);

                if (frame.OwnsTransaction)
                    await unitOfWork.CommitAsync(cancellationToken);

                committed = true;
            }
        }
        catch (Exception exception)
        {
            if (frame.IsOutermost && !committed)
            {
                executionContext.ClearAfterCommitCallbacks();

                if (frame.OwnsTransaction && transactionStarted)
                    await unitOfWork.RollbackAsync(CancellationToken.None);
            }

            if (TryTranslateUniqueViolation(exception, out var conflictException))
                throw conflictException;

            throw;
        }
        finally
        {
            executionContext.TryExit(message, out _);
        }

        // Run after-commit callbacks outside the transaction try/catch so a callback failure
        // never tries to roll back an already-committed transaction.
        if (frame.IsOutermost && committed)
        {
            foreach (var callback in executionContext.TakeAfterCommitCallbacks())
                await callback(cancellationToken);
        }

        return response;
    }

    private Task BeginTransactionAsync(TMessage message, CancellationToken cancellationToken)
    {
        var isolation = message.GetType().GetCustomAttribute<TransactionIsolationAttribute>();

        return isolation is null
            ? unitOfWork.BeginTransactionAsync(cancellationToken)
            : unitOfWork.BeginTransactionAsync(isolation.IsolationLevel, cancellationToken);
    }

    private bool TryTranslateUniqueViolation(Exception exception, out ConflictException conflictException)
    {
        if (exception is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg })
        {
            var errorCode = pg.ConstraintName switch
            {
                string name when name.StartsWith("IX_UserAccountOAuthBinding", StringComparison.OrdinalIgnoreCase) => "OAUTH_ALREADY_BOUND",
                string name when name.StartsWith("IX_UserAccount", StringComparison.OrdinalIgnoreCase) => "ACCOUNT_EXISTS",
                _ => "RESOURCE_CONFLICT"
            };

            conflictException = new ConflictException(localizer.GetError(errorCode), errorCode);
            return true;
        }

        conflictException = null!;
        return false;
    }
}