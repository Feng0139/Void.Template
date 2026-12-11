using Void.Core.Services.Identity;

namespace Void.IntegrationTest;

public class IntegrationTestUser : ICurrentUser
{
    public static readonly Guid DefaultUserId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    public Guid? Id { get; init; } = DefaultUserId;

    public string? UserName { get; init; } = "IntegrationTestUser";

    public IReadOnlyList<string> Scopes { get; init; } = [];

    public bool IsAuthenticated { get; init; } = true;
//#if (IncludeTwoFactor)

    public bool IsTwoFactorEnabled { get; init; }

    public bool IsTwoFactorAuthenticated { get; init; }
//#endif
}
