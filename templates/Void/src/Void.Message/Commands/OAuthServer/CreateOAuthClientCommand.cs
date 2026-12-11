using Mediator;
using Void.Message.Dto.OAuthServer;
using Void.Message.Enum.OAuthServer;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuthServer;

public sealed record CreateOAuthClientCommand(
    string Name,
    string? Description,
    OAuthClientType ClientType,
    IReadOnlyList<string> RedirectUris,
    IReadOnlyList<string> AllowedGrantTypes,
    IReadOnlyList<string> AllowedScopes,
    bool RequirePkce = true,
    bool RequireConsent = true)
    : ICommand<VoidResponse<OAuthClientCreatedDto>>;
