using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Void.Core.Caching.OAuthServer;
using Void.Core.Exceptions;
using Void.Core.Middlewares.UnitOfWork;
using Void.Core.Options;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Entities.OAuthServer;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Account;
using Void.Core.Services.Identity;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Enum.Account;
using Void.Message.Enum.OAuthServer;
using Void.Message.Requests.OAuthServer;

namespace Void.UnitTest.Services.OAuth;

public sealed class OAuthServerServiceFixture : UnitTestBase
{
    private readonly IOAuthAppService _appService = SubstituteFor<IOAuthAppService>();
    private readonly IOAuthAuthorizeRequestStore _requestStore = SubstituteFor<IOAuthAuthorizeRequestStore>();
    private readonly IOAuthAuthorizationCodeStore _codeStore = SubstituteFor<IOAuthAuthorizationCodeStore>();
    private readonly IAccountService _accountService = SubstituteFor<IAccountService>();
    private readonly ITokenService _tokenService = SubstituteFor<ITokenService>();
    private readonly IRepository<OAuthUserConsent> _consentRepository = SubstituteFor<IRepository<OAuthUserConsent>>();
    private readonly IRepository<OAuthRefreshToken> _refreshTokenRepository = SubstituteFor<IRepository<OAuthRefreshToken>>();
    private readonly IUnitOfWorkExecutionContext _uowContext = SubstituteFor<IUnitOfWorkExecutionContext>();
    private readonly ICurrentUser _currentUser = CreateCurrentUser();
    private readonly OAuthServerService _service;

    public OAuthServerServiceFixture()
    {
        var options = Options.Create(new OAuthOptions
        {
            Server = new OAuthServerOptions
            {
                AuthorizeUiUrl = "https://ui.example.com/oauth/authorize",
                AuthorizationCodeExpireSeconds = 180,
                AuthorizeRequestExpireSeconds = 600,
                AccessTokenExpireMinutes = 60,
                IdTokenExpireMinutes = 60,
                RefreshTokenExpireDays = 30
            }
        });

        _service = new OAuthServerService(
            _appService,
            _requestStore,
            _codeStore,
            _accountService,
            _tokenService,
            _consentRepository,
            _refreshTokenRepository,
            _uowContext,
            _currentUser,
            TimeProvider.System,
            options,
            CreateLocalizer<ErrorMessages>());
    }

    [Fact]
    public async Task InitiateAuthorizeAsync_WhenClientUnknown_ThrowsInvalidClientWithoutRedirect()
    {
        _appService.FindActiveByClientIdAsync("missing", Arg.Any<CancellationToken>())
            .Returns((OAuthClient?)null);

        var exception = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.InitiateAuthorizeAsync(
                new OAuthAuthorizeInputBuilder("missing").Build(),
                TestContext.Current.CancellationToken));

        exception.Error.ShouldBe(OAuthServerConstants.Errors.InvalidClient);
    }

    [Fact]
    public async Task InitiateAuthorizeAsync_WhenRedirectUriNotRegistered_ThrowsInvalidRequestWithoutRedirect()
    {
        var client = CreateClient();
        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);

        var exception = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.InitiateAuthorizeAsync(
                new OAuthAuthorizeInputBuilder(client.ClientId) { RedirectUri = "https://evil.example.com/cb" }.Build(),
                TestContext.Current.CancellationToken));

        exception.Error.ShouldBe(OAuthServerConstants.Errors.InvalidRequest);
    }

    [Fact]
    public async Task InitiateAuthorizeAsync_WhenPkceMissingForPublicClient_RedirectsWithInvalidRequestError()
    {
        var client = CreateClient(OAuthClientType.Public);
        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);

        var redirect = await _service.InitiateAuthorizeAsync(
            new OAuthAuthorizeInputBuilder(client.ClientId) { CodeChallenge = null, State = "xyz" }.Build(),
            TestContext.Current.CancellationToken);

        redirect.ShouldStartWith("https://app.example.com/callback?");
        redirect.ShouldContain("error=invalid_request");
        redirect.ShouldContain("state=xyz");
    }

    [Fact]
    public async Task InitiateAuthorizeAsync_WithValidPkceRequest_RedirectsToAuthorizeUi()
    {
        var client = CreateClient();
        var challenge = ComputeS256("my-super-secret-code-verifier-value-1234567890");
        var now = DateTimeOffset.UtcNow;

        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _requestStore.CreateAsync(
                client.ClientId,
                "https://app.example.com/callback",
                Arg.Any<IReadOnlyList<string>>(),
                "state-1",
                challenge,
                "S256",
                "nonce-1",
                Arg.Any<TimeSpan>(),
                null,
                Arg.Any<CancellationToken>())
            .Returns(new OAuthAuthorizeRequest(
                "req-123",
                client.ClientId,
                "https://app.example.com/callback",
                ["openid", "profile"],
                "state-1",
                challenge,
                "S256",
                "nonce-1",
                now,
                now.AddMinutes(10)));

        var redirect = await _service.InitiateAuthorizeAsync(
            new OAuthAuthorizeInputBuilder(client.ClientId)
            {
                Scope = "openid profile",
                State = "state-1",
                CodeChallenge = challenge,
                Nonce = "nonce-1"
            }.Build(),
            TestContext.Current.CancellationToken);

        redirect.ShouldBe("https://ui.example.com/oauth/authorize?request_id=req-123");
    }

    [Fact]
    public async Task DenyAuthorizeAsync_ConsumesRequestAndReturnsAccessDeniedRedirect()
    {
        var now = DateTimeOffset.UtcNow;
        _requestStore.TakeAsync("req-1", Arg.Any<CancellationToken>())
            .Returns(new OAuthAuthorizeRequest(
                "req-1", "void_app", "https://app.example.com/callback", ["openid"], "st-1", null, null, null, now, now.AddMinutes(10)));

        var result = await _service.DenyAuthorizeAsync(
            new DenyOAuthAuthorizeCommand("req-1"), TestContext.Current.CancellationToken);

        result.RedirectUri.ShouldStartWith("https://app.example.com/callback?");
        result.RedirectUri.ShouldContain("error=access_denied");
        result.RedirectUri.ShouldContain("state=st-1");
    }

    [Fact]
    public async Task ExchangeTokenAsync_AuthorizationCode_WithValidPkce_ReturnsAccessIdAndRefreshTokens()
    {
        var client = CreateClient();
        var account = CreateAccount();
        var verifier = "valid-pkce-verifier-value-with-enough-entropy-123456";
        var challenge = ComputeS256(verifier);
        var now = DateTimeOffset.UtcNow;

        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _appService.VerifySecret(client, "client-secret").Returns(true);
        _codeStore.TakeAsync("code-123", Arg.Any<CancellationToken>())
            .Returns(new OAuthAuthorizationCode(
                "code-123",
                client.ClientId,
                account.Id,
                "https://app.example.com/callback",
                ["openid", "profile", "offline_access"],
                challenge,
                "S256",
                "nonce-abc",
                now,
                now,
                now.AddMinutes(3)));
        _accountService.FindByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        _tokenService.CreateOAuthAccessToken(account.Id.ToString(), client.ClientId, Arg.Any<IReadOnlyList<string>>(), Arg.Any<TimeSpan>(), account.UserName)
            .Returns("issued-access-token");
        _tokenService.CreateIdToken(account, client.ClientId, Arg.Any<IReadOnlyList<string>>(), now, Arg.Any<TimeSpan>(), "nonce-abc")
            .Returns("issued-id-token");

        var response = await _service.ExchangeTokenAsync(
            new OAuthTokenExchangeCommand(
                OAuthServerConstants.GrantTypes.AuthorizationCode,
                client.ClientId,
                "client-secret",
                "code-123",
                "https://app.example.com/callback",
                verifier,
                null,
                null),
            TestContext.Current.CancellationToken);

        response.AccessToken.ShouldBe("issued-access-token");
        response.IdToken.ShouldBe("issued-id-token");
        response.RefreshToken.ShouldNotBeNullOrWhiteSpace();
        response.TokenType.ShouldBe("Bearer");
        response.Scope.ShouldBe("openid profile offline_access");
        await _refreshTokenRepository.Received(1).InsertAsync(Arg.Any<OAuthRefreshToken>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExchangeTokenAsync_AuthorizationCode_WithWrongPkceVerifier_ThrowsInvalidGrant()
    {
        var client = CreateClient();
        var challenge = ComputeS256("correct-verifier-1234567890");
        var now = DateTimeOffset.UtcNow;

        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _appService.VerifySecret(client, "client-secret").Returns(true);
        _codeStore.TakeAsync("code-123", Arg.Any<CancellationToken>())
            .Returns(new OAuthAuthorizationCode(
                "code-123", client.ClientId, DefaultUserId, "https://app.example.com/callback",
                ["openid"], challenge, "S256", null, now, now, now.AddMinutes(3)));

        var exception = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.ExchangeTokenAsync(
                new OAuthTokenExchangeCommand(
                    OAuthServerConstants.GrantTypes.AuthorizationCode,
                    client.ClientId,
                    "client-secret",
                    "code-123",
                    "https://app.example.com/callback",
                    "wrong-verifier",
                    null,
                    null),
                TestContext.Current.CancellationToken));

        exception.Error.ShouldBe(OAuthServerConstants.Errors.InvalidGrant);
    }

    [Fact]
    public async Task ExchangeTokenAsync_ClientCredentials_WithConfidentialClient_ReturnsAccessTokenOnly()
    {
        var client = CreateClient();
        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _appService.VerifySecret(client, "client-secret").Returns(true);
        _tokenService.CreateOAuthAccessToken(client.ClientId, client.ClientId, Arg.Any<IReadOnlyList<string>>(), Arg.Any<TimeSpan>(), null)
            .Returns("m2m-access-token");

        var response = await _service.ExchangeTokenAsync(
            new OAuthTokenExchangeCommand(
                OAuthServerConstants.GrantTypes.ClientCredentials,
                client.ClientId,
                "client-secret",
                null,
                null,
                null,
                null,
                "api:read"),
            TestContext.Current.CancellationToken);

        response.AccessToken.ShouldBe("m2m-access-token");
        response.RefreshToken.ShouldBeNull();
        response.IdToken.ShouldBeNull();
        response.Scope.ShouldBe("api:read");
    }

    [Fact]
    public async Task ExchangeTokenAsync_ClientCredentials_WithPublicClient_ThrowsUnauthorizedClient()
    {
        var client = CreateClient(OAuthClientType.Public);
        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _appService.VerifySecret(client, null).Returns(true);

        var exception = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.ExchangeTokenAsync(
                new OAuthTokenExchangeCommand(
                    OAuthServerConstants.GrantTypes.ClientCredentials,
                    client.ClientId,
                    null,
                    null,
                    null,
                    null,
                    null,
                    "api:read"),
                TestContext.Current.CancellationToken));

        exception.Error.ShouldBe(OAuthServerConstants.Errors.UnauthorizedClient);
    }

    [Fact]
    public async Task GetUserInfoAsync_WithoutOpenIdScope_ThrowsInsufficientScopeForbidden()
    {
        _currentUser.Scopes.Returns(["profile"]);

        var exception = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.GetUserInfoAsync(new GetOAuthUserInfoQuery(), TestContext.Current.CancellationToken));

        exception.Error.ShouldBe(OAuthServerConstants.Errors.InsufficientScope);
        exception.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetUserInfoAsync_FiltersClaimsByGrantedScopes()
    {
        var account = CreateAccount();
        _accountService.FindByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        _currentUser.Scopes.Returns(["openid"]);
        var openIdOnly = await _service.GetUserInfoAsync(
            new GetOAuthUserInfoQuery(), TestContext.Current.CancellationToken);

        openIdOnly.Sub.ShouldBe(account.Id.ToString());
        openIdOnly.PreferredUsername.ShouldBeNull();
        openIdOnly.Email.ShouldBeNull();

        _currentUser.Scopes.Returns(["openid", "profile", "email"]);
        var full = await _service.GetUserInfoAsync(
            new GetOAuthUserInfoQuery(), TestContext.Current.CancellationToken);

        full.PreferredUsername.ShouldBe("alice");
        full.Email.ShouldBe("alice@example.com");
        full.EmailVerified.ShouldBe(true);
    }

    [Fact]
    public async Task ExchangeTokenAsync_ClientCredentials_WithBasicAuthHeader_Succeeds()
    {
        var client = CreateClient();
        var basic = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{client.ClientId}:client-secret"));

        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _appService.VerifySecret(client, "client-secret").Returns(true);
        _tokenService.CreateOAuthAccessToken(client.ClientId, client.ClientId, Arg.Any<IReadOnlyList<string>>(), Arg.Any<TimeSpan>(), null)
            .Returns("basic-m2m-token");

        var response = await _service.ExchangeTokenAsync(
            new OAuthTokenExchangeCommand(
                OAuthServerConstants.GrantTypes.ClientCredentials,
                null,
                null,
                null,
                null,
                null,
                null,
                "api:read",
                basic),
            TestContext.Current.CancellationToken);

        response.AccessToken.ShouldBe("basic-m2m-token");
    }

    [Fact]
    public async Task ExchangeTokenAsync_AuthorizationCode_WithTooShortPkceVerifier_ThrowsInvalidGrant()
    {
        var client = CreateClient();
        var shortVerifier = "too-short-verifier";
        var challenge = ComputeS256(shortVerifier);
        var now = DateTimeOffset.UtcNow;

        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _appService.VerifySecret(client, "client-secret").Returns(true);
        _codeStore.TakeAsync("code-short", Arg.Any<CancellationToken>())
            .Returns(new OAuthAuthorizationCode(
                "code-short", client.ClientId, DefaultUserId, "https://app.example.com/callback",
                ["openid"], challenge, "S256", null, now, now, now.AddMinutes(3)));

        var exception = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.ExchangeTokenAsync(
                new OAuthTokenExchangeCommand(
                    OAuthServerConstants.GrantTypes.AuthorizationCode,
                    client.ClientId,
                    "client-secret",
                    "code-short",
                    "https://app.example.com/callback",
                    shortVerifier,
                    null,
                    null),
                TestContext.Current.CancellationToken));

        exception.Error.ShouldBe(OAuthServerConstants.Errors.InvalidGrant);
    }

    [Fact]
    public async Task ExchangeTokenAsync_ClientCredentials_WithOpenIdScope_ThrowsInvalidScope()
    {
        var client = CreateClient();
        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _appService.VerifySecret(client, "client-secret").Returns(true);

        var exception = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.ExchangeTokenAsync(
                new OAuthTokenExchangeCommand(
                    OAuthServerConstants.GrantTypes.ClientCredentials,
                    client.ClientId,
                    "client-secret",
                    null,
                    null,
                    null,
                    null,
                    "openid"),
                TestContext.Current.CancellationToken));

        exception.Error.ShouldBe(OAuthServerConstants.Errors.InvalidScope);
    }

    [Fact]
    public async Task ApproveAuthorizeAsync_WhenAccountDisabled_ThrowsAccountDisabled()
    {
        var disabledAccount = new UserAccount
        {
            Id = DefaultUserId,
            UserName = "alice",
            Status = AccountStatus.Disabled
        };
        _accountService.FindByIdAsync(DefaultUserId, Arg.Any<CancellationToken>()).Returns(disabledAccount);

        var exception = await Should.ThrowAsync<AuthenticationException>(() =>
            _service.ApproveAuthorizeAsync(
                new ApproveOAuthAuthorizeCommand("req-1"),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("ACCOUNT_DISABLED");
    }

    [Fact]
    public async Task ExchangeTokenAsync_WithBothBasicHeaderAndFormSecret_ThrowsInvalidRequest()
    {
        var basic = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("void_test_client:secret-1"));

        var exception = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.ExchangeTokenAsync(
                new OAuthTokenExchangeCommand(
                    OAuthServerConstants.GrantTypes.ClientCredentials,
                    "void_test_client",
                    "secret-2",
                    null,
                    null,
                    null,
                    null,
                    "api:read",
                    basic),
                TestContext.Current.CancellationToken));

        exception.Error.ShouldBe(OAuthServerConstants.Errors.InvalidRequest);
    }

    [Fact]
    public async Task InitiateAuthorizeAsync_LoopbackDynamicPort_MatchesRegisteredLoopbackUri()
    {
        var client = CreateClient(OAuthClientType.Public);
        client.RedirectUris = ["http://127.0.0.1:12345/callback"];
        var challenge = ComputeS256("loopback-pkce-verifier-with-enough-length-1234567890");
        var now = DateTimeOffset.UtcNow;

        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _requestStore.CreateAsync(
                client.ClientId,
                "http://127.0.0.1:54321/callback",
                Arg.Any<IReadOnlyList<string>>(),
                "st",
                challenge,
                "S256",
                null,
                Arg.Any<TimeSpan>(),
                "https://api.example.com/mcp",
                Arg.Any<CancellationToken>())
            .Returns(new OAuthAuthorizeRequest(
                "req-loopback",
                client.ClientId,
                "http://127.0.0.1:54321/callback",
                ["openid"],
                "st",
                challenge,
                "S256",
                null,
                now,
                now.AddMinutes(10),
                "https://api.example.com/mcp"));

        var redirect = await _service.InitiateAuthorizeAsync(
            new OAuthAuthorizeInputBuilder(client.ClientId)
            {
                RedirectUri = "http://127.0.0.1:54321/callback",
                State = "st",
                CodeChallenge = challenge,
                Resource = "https://api.example.com/mcp"
            }.Build(),
            TestContext.Current.CancellationToken);

        redirect.ShouldBe("https://ui.example.com/oauth/authorize?request_id=req-loopback");
    }

    [Fact]
    public async Task InitiateAuthorizeAsync_WithInvalidResource_RedirectsWithInvalidTargetError()
    {
        var client = CreateClient(OAuthClientType.Public);
        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);

        var redirect = await _service.InitiateAuthorizeAsync(
            new OAuthAuthorizeInputBuilder(client.ClientId)
            {
                State = "st-res",
                Resource = "https://api.example.com/mcp#fragment"
            }.Build(),
            TestContext.Current.CancellationToken);

        redirect.ShouldStartWith("https://app.example.com/callback?");
        redirect.ShouldContain("error=invalid_target");
        redirect.ShouldContain("state=st-res");
    }

    [Fact]
    public async Task ExchangeTokenAsync_AuthorizationCode_WithResourceAndDynamicClient_BindsResourceAndTouchesLastUsed()
    {
        var client = CreateClient(OAuthClientType.Public);
        client.IsDynamic = true;
        var account = CreateAccount();
        var verifier = "dynamic-client-pkce-verifier-with-enough-entropy-12345";
        var challenge = ComputeS256(verifier);
        var now = DateTimeOffset.UtcNow;
        const string resource = "https://api.example.com/mcp";

        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _appService.VerifySecret(client, null).Returns(true);
        _codeStore.TakeAsync("code-dcr", Arg.Any<CancellationToken>())
            .Returns(new OAuthAuthorizationCode(
                "code-dcr",
                client.ClientId,
                account.Id,
                "https://app.example.com/callback",
                ["openid", "offline_access"],
                challenge,
                "S256",
                null,
                now,
                now,
                now.AddMinutes(3),
                resource));
        _accountService.FindByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        _tokenService.CreateOAuthAccessToken(
                account.Id.ToString(),
                client.ClientId,
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<TimeSpan>(),
                account.UserName,
                resource)
            .Returns("mcp-access-token");
        _tokenService.CreateIdToken(account, client.ClientId, Arg.Any<IReadOnlyList<string>>(), now, Arg.Any<TimeSpan>(), null)
            .Returns("mcp-id-token");

        var response = await _service.ExchangeTokenAsync(
            new OAuthTokenExchangeCommand(
                OAuthServerConstants.GrantTypes.AuthorizationCode,
                client.ClientId,
                null,
                "code-dcr",
                "https://app.example.com/callback",
                verifier,
                null,
                null,
                null,
                resource),
            TestContext.Current.CancellationToken);

        response.AccessToken.ShouldBe("mcp-access-token");
        await _appService.Received(1).TouchLastUsedAsync(client.ClientId, Arg.Any<CancellationToken>());
        await _refreshTokenRepository.Received(1).InsertAsync(
            Arg.Is<OAuthRefreshToken>(rt => rt.Resource == resource),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExchangeTokenAsync_AuthorizationCode_WithMismatchedResource_ThrowsInvalidTarget()
    {
        var client = CreateClient(OAuthClientType.Public);
        var verifier = "mismatch-resource-pkce-verifier-with-enough-entropy-123";
        var challenge = ComputeS256(verifier);
        var now = DateTimeOffset.UtcNow;

        _appService.FindActiveByClientIdAsync(client.ClientId, Arg.Any<CancellationToken>()).Returns(client);
        _appService.VerifySecret(client, null).Returns(true);
        _codeStore.TakeAsync("code-res", Arg.Any<CancellationToken>())
            .Returns(new OAuthAuthorizationCode(
                "code-res",
                client.ClientId,
                DefaultUserId,
                "https://app.example.com/callback",
                ["openid"],
                challenge,
                "S256",
                null,
                now,
                now,
                now.AddMinutes(3),
                "https://api.example.com/mcp"));

        var ex = await Should.ThrowAsync<OAuthServerException>(() =>
            _service.ExchangeTokenAsync(
                new OAuthTokenExchangeCommand(
                    OAuthServerConstants.GrantTypes.AuthorizationCode,
                    client.ClientId,
                    null,
                    "code-res",
                    "https://app.example.com/callback",
                    verifier,
                    null,
                    null,
                    null,
                    "https://other.example.com/mcp"),
                TestContext.Current.CancellationToken));

        ex.Error.ShouldBe(OAuthServerConstants.Errors.InvalidTarget);
    }

    private static OAuthClient CreateClient(OAuthClientType clientType = OAuthClientType.Confidential)
    {
        return new OAuthClient
        {
            Id = Guid.NewGuid(),
            ClientId = "void_test_client",
            ClientSecretHash = clientType == OAuthClientType.Confidential ? "hashed" : null,
            Name = "Test App",
            ClientType = clientType,
            RedirectUris = ["https://app.example.com/callback"],
            AllowedGrantTypes = OAuthServerConstants.GrantTypes.All,
            AllowedScopes = ["openid", "profile", "email", "offline_access", "api:read"],
            RequirePkce = true,
            RequireConsent = true,
            IsActive = true
        };
    }

    private static UserAccount CreateAccount()
    {
        return new UserAccount
        {
            Id = DefaultUserId,
            UserName = "alice",
            Email = "alice@example.com",
            EmailVerifiedAt = DateTimeOffset.UtcNow,
            Status = AccountStatus.Active
        };
    }

    private static string ComputeS256(string verifier)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private sealed class OAuthAuthorizeInputBuilder(string clientId)
    {
        public string? RedirectUri { get; init; } = "https://app.example.com/callback";
        public string? ResponseType { get; init; } = "code";
        public string? Scope { get; init; } = "openid";
        public string? State { get; init; } = "state";
        public string? CodeChallenge { get; init; } = ComputeS256("default-pkce-verifier-with-enough-length-1234567890");
        public string? CodeChallengeMethod { get; init; } = "S256";
        public string? Nonce { get; init; }
        public string? Resource { get; init; }

        public OAuthInitiateAuthorizeCommand Build()
        {
            return new OAuthInitiateAuthorizeCommand(
                clientId,
                RedirectUri,
                ResponseType,
                Scope,
                State,
                CodeChallenge,
                CodeChallengeMethod,
                Nonce,
                Resource);
        }
    }
}
