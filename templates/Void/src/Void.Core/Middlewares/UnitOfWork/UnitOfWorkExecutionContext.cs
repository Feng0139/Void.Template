using Void.Core.DependencyInjection;

namespace Void.Core.Middlewares.UnitOfWork;

public sealed class UnitOfWorkExecutionContext : IUnitOfWorkExecutionContext, IScopedDependency
{
    private readonly Stack<UnitOfWorkExecutionFrame> _frames = new();
    private readonly List<Func<CancellationToken, Task>> _afterCommitCallbacks = [];

    public UnitOfWorkExecutionFrame Enter(object message, bool transactionExists)
    {
        var isOutermost = _frames.Count == 0;
        var frame = new UnitOfWorkExecutionFrame(
            IsOutermost: isOutermost,
            OwnsTransaction: isOutermost && !transactionExists);

        _frames.Push(frame);

        return frame;
    }

    public bool TryExit(object message, out UnitOfWorkExecutionFrame frame)
    {
        return _frames.TryPop(out frame);
    }

    public void EnqueueAfterCommit(Func<CancellationToken, Task> callback)
    {
        _afterCommitCallbacks.Add(callback);
    }

    public IReadOnlyList<Func<CancellationToken, Task>> TakeAfterCommitCallbacks()
    {
        var callbacks = _afterCommitCallbacks.ToList();
        _afterCommitCallbacks.Clear();
        return callbacks;
    }

    public void ClearAfterCommitCallbacks()
    {
        _afterCommitCallbacks.Clear();
    }
}
