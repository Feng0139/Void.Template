namespace Void.Core.Middlewares.UnitOfWork;

public readonly record struct UnitOfWorkExecutionFrame(bool IsOutermost, bool OwnsTransaction);

public interface IUnitOfWorkExecutionContext
{
    UnitOfWorkExecutionFrame Enter(object message, bool transactionExists);

    bool TryExit(object message, out UnitOfWorkExecutionFrame frame);

    void EnqueueAfterCommit(Func<CancellationToken, Task> callback);

    IReadOnlyList<Func<CancellationToken, Task>> TakeAfterCommitCallbacks();

    void ClearAfterCommitCallbacks();
}
