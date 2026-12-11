using Void.Core.DependencyInjection;

namespace Void.Core.Jobs;

public interface IJob : IScopedDependency
{
    string JobId { get; }

    Task Execute();
}

public interface IForgetJob : IJob
{
}

public interface IDelayedJob : IJob
{
    TimeSpan Delay { get; }
}

public interface IRecurringJob : IJob
{
    string CronExpression { get; }
}
