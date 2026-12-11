using Mediator;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuthServer;

public sealed record UpdateOAuthClientCommand(
    Guid Id,
    string Name,
    string? Description,
    IReadOnlyList<string> RedirectUris,
    IReadOnlyList<string> AllowedGrantTypes,
    IReadOnlyList<string> AllowedScopes,
    bool RequirePkce,
    bool RequireConsent,
    bool IsActive)
    : ICommand<VoidResponse<OAuthClientDto>>;
