using System.Net;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Options;
using Void.Core.Persistence.Entities.OAuthServer;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Enum.OAuthServer;

namespace Void.UnitTest.Services.OAuth;

public sealed class OAuthAppServiceFixture : UnitTestBase
{
    private readonly IRepository<OAuthClient> _clientRepository = SubstituteFor<IRepository<OAuthClient>>();
    private readonly IRepository<OAuthUserConsent> _consentRepository = SubstituteFor<IRepository<OAuthUserConsent>>();
    private readonly IRepository<OAuthRefreshToken> _refreshTokenRepository = SubstituteFor<IRepository<OAuthRefreshToken>>();
    private readonly OAuthAppService _service;

    public OAuthAppServiceFixture()
    {
        _service = CreateService();
    }

    private OAuthAppService CreateService(OAuthServerOptions? serverOptions = null)
    {
        return new OAuthAppService(
            _clientRepository,
            _consentRepository,
            _refreshTokenRepository,
            CreateCurrentUser(),
            TimeProvider.System,
            Options.Create(new OAuthOptions { Server = serverOptions ?? new OAuthServerOptions() }),
            CreateLocalizer<ErrorMessages>());
    }

    [Fact]
    public async Task CreateAsync_ConfidentialClient_ReturnsPlainSecretAndStoresVerifiableHash()
    {
        OAuthClient? persisted = null;
        _clientRepository
            .InsertAsync(Arg.Do<OAuthClient>(entity => persisted = entity), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var result = await _service.CreateAsync(
            new CreateOAuthClientCommand(
                "My Backend App",
                "Demo",
                OAuthClientType.Confidential,
                ["https://app.example.com/callback"],
                [OAuthServerConstants.GrantTypes.AuthorizationCode],
                ["openid", "profile"]),
            TestContext.Current.CancellationToken);

        result.Client.ClientId.ShouldStartWith("void_");
        result.Client.CreatedBy.ShouldBe(DefaultUserId);
        result.ClientSecret.ShouldNotBeNullOrWhiteSpace();
        persisted.ShouldNotBeNull();
        persisted.ClientSecretHash.ShouldNotBeNullOrWhiteSpace();
        persisted.ClientSecretHash.ShouldNotBe(result.ClientSecret);

        _service.VerifySecret(persisted, result.ClientSecret).ShouldBeTrue();
        _service.VerifySecret(persisted, "wrong-secret").ShouldBeFalse();
        _service.VerifySecret(persisted, null).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateAsync_PublicClient_HasNoSecretAndForcesPkce()
    {
        OAuthClient? persisted = null;
        _clientRepository
            .InsertAsync(Arg.Do<OAuthClient>(entity => persisted = entity), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var result = await _service.CreateAsync(
            new CreateOAuthClientCommand(
                "My SPA",
                null,
                OAuthClientType.Public,
                ["https://spa.example.com/callback"],
                [OAuthServerConstants.GrantTypes.AuthorizationCode],
                ["openid"],
                RequirePkce: false),
            TestContext.Current.CancellationToken);

        result.ClientSecret.ShouldBeNull();
        result.Client.RequirePkce.ShouldBeTrue();
        persisted.ShouldNotBeNull();
        persisted.ClientSecretHash.ShouldBeNull();
        _service.VerifySecret(persisted, null).ShouldBeTrue();
    }

    [Fact]
    public async Task RegisterDynamicAsync_PublicMcpClientWithLoopbackRedirect_CreatesDynamicPublicClient()
    {
        OAuthClient? persisted = null;
        _clientRepository
            .InsertAsync(Arg.Do<OAuthClient>(entity => persisted = entity), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var response = await _service.RegisterDynamicAsync(
            new RegisterDynamicOAuthClientCommand(
                ClientName: "Cursor MCP",
                RedirectUris: ["http://127.0.0.1:54321/callback", "cursor://mcp/callback"],
                GrantTypes: [OAuthServerConstants.GrantTypes.AuthorizationCode, OAuthServerConstants.GrantTypes.RefreshToken],
                ResponseTypes: [OAuthServerConstants.ResponseTypes.Code],
                TokenEndpointAuthMethod: OAuthServerConstants.TokenEndpointAuthMethods.None,
                Scope: "openid profile offline_access"),
            TestContext.Current.CancellationToken);

        response.ClientId.ShouldStartWith("void_dcr_");
        response.ClientSecret.ShouldBeNull();
        response.ClientSecretExpiresAt.ShouldBeNull();
        response.TokenEndpointAuthMethod.ShouldBe(OAuthServerConstants.TokenEndpointAuthMethods.None);
        response.ClientName.ShouldBe("Cursor MCP");
        response.RedirectUris.ShouldBe(["http://127.0.0.1:54321/callback", "cursor://mcp/callback"]);
        response.Scope.ShouldBe("openid profile offline_access");

        persisted.ShouldNotBeNull();
        persisted.IsDynamic.ShouldBeTrue();
        persisted.CreatedBy.ShouldBeNull();
        persisted.ClientType.ShouldBe(OAuthClientType.Public);
        persisted.RequirePkce.ShouldBeTrue();
        persisted.RequireConsent.ShouldBeTrue();
        persisted.ClientSecretHash.ShouldBeNull();
    }

    [Fact]
    public async Task RegisterDynamicAsync_DefaultAuthMethod_CreatesConfidentialClientWithVerifiableSecret()
    {
        OAuthClient? persisted = null;
        _clientRepository
            .InsertAsync(Arg.Do<OAuthClient>(entity => persisted = entity), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var response = await _service.RegisterDynamicAsync(
            new RegisterDynamicOAuthClientCommand(
                ClientName: "Claude Desktop",
                RedirectUris: ["https://claude.ai/api/mcp/auth_callback"],
                GrantTypes: null,
                ResponseTypes: null,
                TokenEndpointAuthMethod: null,
                Scope: null),
            TestContext.Current.CancellationToken);

        response.ClientId.ShouldStartWith("void_dcr_");
        response.ClientSecret.ShouldNotBeNullOrWhiteSpace();
        response.ClientSecretExpiresAt.ShouldBe(0);
        response.TokenEndpointAuthMethod.ShouldBe(OAuthServerConstants.TokenEndpointAuthMethods.ClientSecretBasic);
        response.GrantTypes.ShouldBe([OAuthServerConstants.GrantTypes.AuthorizationCode]);
        response.ResponseTypes.ShouldBe([OAuthServerConstants.ResponseTypes.Code]);

        persisted.ShouldNotBeNull();
        persisted.ClientType.ShouldBe(OAuthClientType.Confidential);
        persisted.RequirePkce.ShouldBeTrue();
        persisted.RequireConsent.ShouldBeTrue();
        _service.VerifySecret(persisted, response.ClientSecret).ShouldBeTrue();
    }

    [Fact]
    public async Task RegisterDynamicAsync_WhenDisabled_ThrowsAccessDeniedForbidden()
    {
        var service = CreateService(new OAuthServerOptions
        {
            DynamicClientRegistration = new OAuthDynamicClientRegistrationOptions { Enable = false }
        });

        var ex = await Should.ThrowAsync<OAuthServerException>(() =>
            service.RegisterDynamicAsync(
                new RegisterDynamicOAuthClientCommand(
                    "Client", ["https://app.example.com/cb"], null, null, "none", null),
                TestContext.Current.CancellationToken));

        ex.Error.ShouldBe(OAuthServerConstants.Errors.AccessDenied);
        ex.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RegisterDynamicAsync_WithClientCredentialsGrant_ThrowsInvalidClientMetadata()
    {
        var ex = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.RegisterDynamicAsync(
                new RegisterDynamicOAuthClientCommand(
                    "M2M Attempt",
                    ["https://app.example.com/cb"],
                    [OAuthServerConstants.GrantTypes.ClientCredentials],
                    [],
                    OAuthServerConstants.TokenEndpointAuthMethods.ClientSecretPost,
                    "openid"),
                TestContext.Current.CancellationToken));

        ex.Error.ShouldBe(OAuthServerConstants.Errors.InvalidClientMetadata);
    }

    [Theory]
    [InlineData("http://evil.example.com/callback")]
    [InlineData("https://app.example.com/callback#frag")]
    [InlineData("javascript:alert(1)")]
    [InlineData("unknownscheme://callback")]
    public async Task RegisterDynamicAsync_WithDisallowedRedirectUri_ThrowsInvalidRedirectUri(string invalidUri)
    {
        var ex = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.RegisterDynamicAsync(
                new RegisterDynamicOAuthClientCommand(
                    "Bad Redirect",
                    [invalidUri],
                    [OAuthServerConstants.GrantTypes.AuthorizationCode],
                    [OAuthServerConstants.ResponseTypes.Code],
                    OAuthServerConstants.TokenEndpointAuthMethods.None,
                    "openid"),
                TestContext.Current.CancellationToken));

        ex.Error.ShouldBe(OAuthServerConstants.Errors.InvalidRedirectUri);
    }

    [Fact]
    public async Task RegisterDynamicAsync_WithDisallowedScope_ThrowsInvalidClientMetadata()
    {
        var ex = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.RegisterDynamicAsync(
                new RegisterDynamicOAuthClientCommand(
                    "Scope Abuse",
                    ["http://localhost:8080/cb"],
                    [OAuthServerConstants.GrantTypes.AuthorizationCode],
                    [OAuthServerConstants.ResponseTypes.Code],
                    OAuthServerConstants.TokenEndpointAuthMethods.None,
                    "openid admin:all"),
                TestContext.Current.CancellationToken));

        ex.Error.ShouldBe(OAuthServerConstants.Errors.InvalidClientMetadata);
    }
}
