using NSubstitute;
using Shouldly;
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
        _service = new OAuthAppService(
            _clientRepository,
            _consentRepository,
            _refreshTokenRepository,
            CreateCurrentUser(),
            TimeProvider.System,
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
}
