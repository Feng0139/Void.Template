namespace Void.Core.Services.Identity;

public interface ICurrentUser
{
    Guid? Id { get; }

    string? UserName { get; }

    IReadOnlyList<string> Scopes { get; }

    bool IsAuthenticated { get; }
}
