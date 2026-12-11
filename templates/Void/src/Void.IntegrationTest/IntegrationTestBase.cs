using DryIoc;
using Mediator;
using Void.Core.Persistence.Db;

namespace Void.IntegrationTest;

public abstract class IntegrationTestBase(IntegrationTestFixture fixture) : IAsyncLifetime
{
    protected internal static CancellationToken TestCancellationToken => TestContext.Current.CancellationToken;

    protected internal Task<TResponse> SendAsync<TResponse>(
        ICommand<TResponse> command,
        Action<IContainer>? extraRegistration = null)
    {
        return Run<IMediator, TResponse>(
            async mediator => await mediator.Send(command, TestCancellationToken),
            extraRegistration);
    }

    protected internal Task<TResponse> SendAsync<TResponse>(
        IQuery<TResponse> query,
        Action<IContainer>? extraRegistration = null)
    {
        return Run<IMediator, TResponse>(
            async mediator => await mediator.Send(query, TestCancellationToken),
            extraRegistration);
    }

    protected internal Task Run<T>(Func<T, Task> action, Action<IContainer>? extraRegistration = null)
        where T : notnull
    {
        return fixture.ExecuteInScopeAsync(async scope =>
        {
            await action(scope.Resolve<T>());
            return true;
        }, extraRegistration);
    }

    protected internal Task<TResult> Run<T, TResult>(
        Func<T, Task<TResult>> action,
        Action<IContainer>? extraRegistration = null)
        where T : notnull
    {
        return fixture.ExecuteInScopeAsync(scope => action(scope.Resolve<T>()), extraRegistration);
    }

    protected internal Task Run<T1, T2>(Func<T1, T2, Task> action, Action<IContainer>? extraRegistration = null)
        where T1 : notnull
        where T2 : notnull
    {
        return fixture.ExecuteInScopeAsync(async scope =>
        {
            await action(scope.Resolve<T1>(), scope.Resolve<T2>());
            return true;
        }, extraRegistration);
    }

    protected internal Task RunWithUnitOfWork<T>(Func<T, Task> action, Action<IContainer>? extraRegistration = null)
        where T : notnull
    {
        return fixture.ExecuteInScopeAsync(async scope =>
        {
            var unitOfWork = scope.Resolve<IUnitOfWork>();
            await action(scope.Resolve<T>());
            await unitOfWork.SaveChangesAsync(TestCancellationToken);
            return true;
        }, extraRegistration);
    }

    protected internal Task<TResult> RunWithUnitOfWork<T, TResult>(
        Func<T, Task<TResult>> action,
        Action<IContainer>? extraRegistration = null)
        where T : notnull
    {
        return fixture.ExecuteInScopeAsync(async scope =>
        {
            var unitOfWork = scope.Resolve<IUnitOfWork>();
            var result = await action(scope.Resolve<T>());
            await unitOfWork.SaveChangesAsync(TestCancellationToken);
            return result;
        }, extraRegistration);
    }

    public virtual ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public virtual ValueTask DisposeAsync() => new(fixture.ResetDatabaseAsync());
}
