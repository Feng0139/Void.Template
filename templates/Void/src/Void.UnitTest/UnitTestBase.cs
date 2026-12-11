using Microsoft.Extensions.Localization;
using NSubstitute;
using Void.Core.Services.Identity;

namespace Void.UnitTest;

public abstract class UnitTestBase
{
    protected static readonly Guid DefaultUserId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    protected static T SubstituteFor<T>() where T : class => Substitute.For<T>();

    protected static ICurrentUser CreateCurrentUser(
        Guid? id = null,
        string? userName = "UnitTestUser",
        bool isAuthenticated = true,
        IReadOnlyList<string>? scopes = null
//#if (IncludeTwoFactor)
        , bool isTwoFactorEnabled = false
        , bool isTwoFactorAuthenticated = false
//#endif
        )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(isAuthenticated ? id ?? DefaultUserId : null);
        currentUser.UserName.Returns(isAuthenticated ? userName : null);
        currentUser.Scopes.Returns(scopes ?? []);
        currentUser.IsAuthenticated.Returns(isAuthenticated);
//#if (IncludeTwoFactor)
        currentUser.IsTwoFactorEnabled.Returns(isAuthenticated && isTwoFactorEnabled);
        currentUser.IsTwoFactorAuthenticated.Returns(isAuthenticated && isTwoFactorAuthenticated);
//#endif
        return currentUser;
    }

    protected static IStringLocalizer<T> CreateLocalizer<T>()
    {
        var localizer = Substitute.For<IStringLocalizer<T>>();
        localizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        localizer[Arg.Any<string>(), Arg.Any<object[]>()]
            .Returns(call => new LocalizedString(call.ArgAt<string>(0), call.ArgAt<string>(0)));
        return localizer;
    }
}
