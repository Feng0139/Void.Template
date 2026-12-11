using Mediator;
using NSubstitute;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Middlewares.TwoFactor;
using Void.Core.Resources;
using Void.Core.Services.Identity;
using Void.Message.Attributes;
using Void.Message.Responses;

namespace Void.UnitTest.Middlewares;

public sealed class TwoFactorBehaviorFixture : UnitTestBase
{
    [Fact]
    public async Task Handle_WhenMessageDoesNotRequireTwoFactor_PassesThrough()
    {
        var currentUser = CreateCurrentUser(isAuthenticated: false);
        var behavior = CreateBehavior<UnprotectedCommand>(currentUser, isEnabledInCenter: true);

        var response = await behavior.Handle(
            new UnprotectedCommand(),
            (_, _) => ValueTask.FromResult(VoidResponse.Ok()),
            TestContext.Current.CancellationToken);

        response.Success.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenProtectedAndUnauthenticated_ThrowsAuthenticationException()
    {
        var currentUser = CreateCurrentUser(isAuthenticated: false);
        var behavior = CreateBehavior<ProtectedCommand>(currentUser, isEnabledInCenter: true);

        var exception = await Should.ThrowAsync<AuthenticationException>(async () =>
            await behavior.Handle(
                new ProtectedCommand(),
                (_, _) => ValueTask.FromResult(VoidResponse.Ok()),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("AUTH_REQUIRED");
    }

    [Fact]
    public async Task Handle_WhenTwoFactorEnabledAndSessionNotTwoFactorAuthenticated_ThrowsForbidden()
    {
        var currentUser = CreateCurrentUser(isTwoFactorEnabled: true, isTwoFactorAuthenticated: false);
        var behavior = CreateBehavior<ProtectedCommand>(currentUser, isEnabledInCenter: true);

        var exception = await Should.ThrowAsync<ForbiddenException>(async () =>
            await behavior.Handle(
                new ProtectedCommand(),
                (_, _) => ValueTask.FromResult(VoidResponse.Ok()),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("TWO_FACTOR_AUTHENTICATION_REQUIRED");
    }

    [Fact]
    public async Task Handle_WhenTwoFactorEnabledAndSessionTwoFactorAuthenticated_PassesThrough()
    {
        var currentUser = CreateCurrentUser(isTwoFactorEnabled: true, isTwoFactorAuthenticated: true);
        var behavior = CreateBehavior<ProtectedCommand>(currentUser, isEnabledInCenter: true);

        var response = await behavior.Handle(
            new ProtectedCommand(),
            (_, _) => ValueTask.FromResult(VoidResponse.Ok()),
            TestContext.Current.CancellationToken);

        response.Success.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenTwoFactorNotEnabled_PassesThrough()
    {
        var currentUser = CreateCurrentUser(isTwoFactorEnabled: false, isTwoFactorAuthenticated: false);
        var behavior = CreateBehavior<ProtectedCommand>(currentUser, isEnabledInCenter: false);

        var response = await behavior.Handle(
            new ProtectedCommand(),
            (_, _) => ValueTask.FromResult(VoidResponse.Ok()),
            TestContext.Current.CancellationToken);

        response.Success.ShouldBeTrue();
    }

    private static TwoFactorBehavior<TMessage, VoidResponse> CreateBehavior<TMessage>(
        ICurrentUser currentUser, bool isEnabledInCenter)
        where TMessage : IMessage
    {
//#if (EnableTwoFactorCenter)
        var twoFactorService = SubstituteFor<ITwoFactorService>();
        twoFactorService.IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(isEnabledInCenter);
        return new TwoFactorBehavior<TMessage, VoidResponse>(
            currentUser,
            CreateLocalizer<ErrorMessages>(),
            twoFactorService);
//#endif
/*#if (EnableTwoFactorClient)
        return new TwoFactorBehavior<TMessage, VoidResponse>(
            currentUser,
            CreateLocalizer<ErrorMessages>());
#endif*/
    }

    private sealed record UnprotectedCommand : ICommand<VoidResponse>;

    [RequireTwoFactor]
    private sealed record ProtectedCommand : ICommand<VoidResponse>;
}
