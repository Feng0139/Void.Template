using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using DryIoc;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.OAuthServer;
using Void.Core.Persistence.Repositories;
using Void.Core.Services.Identity;
using Void.Core.Services.OAuth;
using Void.IntegrationTest.Utils;
using Void.Message.Commands.OAuthServer;
using Void.Message.Enum.OAuthServer;
using Void.Message.Requests.OAuthServer;

namespace Void.IntegrationTest.Services.OAuth;

public sealed class OAuthServerFlowFixture(IntegrationTestFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task AuthorizationCodeFlow_EndToEnd_WithPkceConsentRefreshUserInfoAndRevoke()
    {
        var account = await this.RegisterAccountAsync("alice", "Password123!", "alice@example.com");

        var created = await SendAsync(
            new CreateOAuthClientCommand(
                "Third-Party Portal",
                "Demo OIDC Client",
                OAuthClientType.Confidential,
                ["https://client.example.com/callback"],
                [OAuthServerConstants.GrantTypes.AuthorizationCode, OAuthServerConstants.GrantTypes.RefreshToken],
                ["openid", "profile", "email", "offline_access"]),
            AsUser(account.Id, account.UserName));

        var clientId = created.Data!.Client.ClientId;
        var clientSecret = created.Data.ClientSecret!;
        var basicAuth = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));

        var codeVerifier = "integration-test-pkce-verifier-with-sufficient-length-0123456789";
        var codeChallenge = ComputeS256(codeVerifier);

        // 1. Initiate /oauth/authorize -> redirects to AuthorizeUiUrl?request_id=...
        var uiRedirect = await SendAsync(new OAuthInitiateAuthorizeCommand(
            clientId,
            "https://client.example.com/callback",
            "code",
            "openid profile email offline_access",
            "state-xyz",
            codeChallenge,
            "S256",
            "nonce-123"));

        uiRedirect.ShouldStartWith("https://localhost:3000/oauth/authorize?request_id=");
        var requestId = ExtractQueryParam(uiRedirect, "request_id");
        requestId.ShouldNotBeNullOrWhiteSpace();

        // 2. Fetch authorize context before consent -> CanAutoApprove is false
        var context = await SendAsync(
            new GetOAuthAuthorizeContextQuery(requestId),
            AsUser(account.Id, account.UserName));

        context.Data.ShouldNotBeNull();
        context.Data.ClientId.ShouldBe(clientId);
        context.Data.CanAutoApprove.ShouldBeFalse();
        context.Data.Scopes.ShouldContain("openid");

        // 3. Approve -> persists consent and issues one-time authorization code
        var decision = await SendAsync(
            new ApproveOAuthAuthorizeCommand(requestId),
            AsUser(account.Id, account.UserName));

        decision.Data.ShouldNotBeNull();
        decision.Data.RedirectUri.ShouldStartWith("https://client.example.com/callback?");
        ExtractQueryParam(decision.Data.RedirectUri, "state").ShouldBe("state-xyz");
        var code = ExtractQueryParam(decision.Data.RedirectUri, "code");
        code.ShouldNotBeNullOrWhiteSpace();

        // 4. Exchange code for tokens via Basic Auth + PKCE
        var tokenResponse = await SendAsync(new OAuthTokenExchangeCommand(
            OAuthServerConstants.GrantTypes.AuthorizationCode,
            null,
            null,
            code,
            "https://client.example.com/callback",
            codeVerifier,
            null,
            null,
            basicAuth));

        tokenResponse.TokenType.ShouldBe("Bearer");
        tokenResponse.AccessToken.ShouldNotBeNullOrWhiteSpace();
        tokenResponse.IdToken.ShouldNotBeNullOrWhiteSpace();
        tokenResponse.RefreshToken.ShouldNotBeNullOrWhiteSpace();

        var handler = new JwtSecurityTokenHandler();
        var accessJwt = handler.ReadJwtToken(tokenResponse.AccessToken);
        accessJwt.Subject.ShouldBe(account.Id.ToString());
        accessJwt.Claims.Single(c => c.Type == "client_id").Value.ShouldBe(clientId);
        accessJwt.Claims.Single(c => c.Type == "scope").Value.ShouldBe("openid profile email offline_access");

        var idJwt = handler.ReadJwtToken(tokenResponse.IdToken);
        idJwt.Subject.ShouldBe(account.Id.ToString());
        idJwt.Audiences.ShouldContain(clientId);
        idJwt.Claims.Single(c => c.Type == "nonce").Value.ShouldBe("nonce-123");
        idJwt.Claims.Single(c => c.Type == "preferred_username").Value.ShouldBe("alice");
        idJwt.Claims.Single(c => c.Type == "email").Value.ShouldBe("alice@example.com");

        // 5. Replaying the same authorization code must fail (single-use)
        var replayCodeEx = await Should.ThrowAsync<OAuthServerException>(() =>
            SendAsync(new OAuthTokenExchangeCommand(
                OAuthServerConstants.GrantTypes.AuthorizationCode,
                null,
                null,
                code,
                "https://client.example.com/callback",
                codeVerifier,
                null,
                null,
                basicAuth)));
        replayCodeEx.Error.ShouldBe(OAuthServerConstants.Errors.InvalidGrant);

        // 6. Second authorize for same scopes now has CanAutoApprove = true
        var secondUiRedirect = await SendAsync(new OAuthInitiateAuthorizeCommand(
            clientId,
            "https://client.example.com/callback",
            "code",
            "openid profile",
            "state-2",
            codeChallenge,
            "S256",
            null));
        var secondRequestId = ExtractQueryParam(secondUiRedirect, "request_id")!;
        var secondContext = await SendAsync(
            new GetOAuthAuthorizeContextQuery(secondRequestId),
            AsUser(account.Id, account.UserName));
        secondContext.Data!.CanAutoApprove.ShouldBeTrue();

        // 7. Refresh token rotation with temporary scope narrowing (RFC 6749 §6)
        var refreshed = await SendAsync(new OAuthTokenExchangeCommand(
            OAuthServerConstants.GrantTypes.RefreshToken,
            null,
            null,
            null,
            null,
            null,
            tokenResponse.RefreshToken,
            "openid profile",
            basicAuth));

        refreshed.AccessToken.ShouldNotBeNullOrWhiteSpace();
        refreshed.RefreshToken.ShouldNotBeNullOrWhiteSpace();
        refreshed.RefreshToken.ShouldNotBe(tokenResponse.RefreshToken);
        refreshed.Scope.ShouldBe("openid profile");

        // Subsequent refresh without narrowing still recovers full originally granted scopes
        var refreshedAgain = await SendAsync(new OAuthTokenExchangeCommand(
            OAuthServerConstants.GrantTypes.RefreshToken,
            null,
            null,
            null,
            null,
            null,
            refreshed.RefreshToken,
            null,
            basicAuth));
        refreshedAgain.Scope.ShouldBe("openid profile email offline_access");

        // Old refresh token can no longer be used
        var replayRefreshEx = await Should.ThrowAsync<OAuthServerException>(() =>
            SendAsync(new OAuthTokenExchangeCommand(
                OAuthServerConstants.GrantTypes.RefreshToken,
                null,
                null,
                null,
                null,
                null,
                tokenResponse.RefreshToken,
                null,
                basicAuth)));
        replayRefreshEx.Error.ShouldBe(OAuthServerConstants.Errors.InvalidGrant);

        // 8. UserInfo endpoint respects granted scopes
        var userInfo = await SendAsync(
            new GetOAuthUserInfoQuery(),
            AsUser(account.Id, account.UserName, ["openid", "profile", "email"]));
        userInfo.Sub.ShouldBe(account.Id.ToString());
        userInfo.PreferredUsername.ShouldBe("alice");
        userInfo.Email.ShouldBe("alice@example.com");

        // 9. Revoke refresh token (RFC 7009)
        await SendAsync(new OAuthTokenRevokeCommand(null, null, refreshedAgain.RefreshToken, basicAuth));

        var afterRevokeEx = await Should.ThrowAsync<OAuthServerException>(() =>
            SendAsync(new OAuthTokenExchangeCommand(
                OAuthServerConstants.GrantTypes.RefreshToken,
                null,
                null,
                null,
                null,
                null,
                refreshedAgain.RefreshToken,
                null,
                basicAuth)));
        afterRevokeEx.Error.ShouldBe(OAuthServerConstants.Errors.InvalidGrant);

        // 10. User views and revokes consent
        var consents = await SendAsync(new GetMyOAuthConsentsQuery(), AsUser(account.Id, account.UserName));
        consents.Data.ShouldNotBeNull();
        consents.Data.Count.ShouldBe(1);
        consents.Data[0].ClientId.ShouldBe(clientId);

        await SendAsync(new RevokeOAuthConsentCommand(clientId), AsUser(account.Id, account.UserName));

        await Run<IRepository<OAuthUserConsent>>(async repository =>
        {
            var remaining = await repository.ToListAsync(x => x.AccountId == account.Id, TestCancellationToken);
            remaining.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task ClientCredentialsFlow_IssuesAccessTokenWithClientSubject()
    {
        var account = await this.RegisterAccountAsync("service_owner");
        var created = await SendAsync(
            new CreateOAuthClientCommand(
                "Backend Worker",
                null,
                OAuthClientType.Confidential,
                [],
                [OAuthServerConstants.GrantTypes.ClientCredentials],
                ["api:read", "api:write"]),
            AsUser(account.Id, account.UserName));

        var clientId = created.Data!.Client.ClientId;
        var clientSecret = created.Data.ClientSecret!;
        var basicAuth = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));

        var response = await SendAsync(new OAuthTokenExchangeCommand(
            OAuthServerConstants.GrantTypes.ClientCredentials,
            null,
            null,
            null,
            null,
            null,
            null,
            "api:read",
            basicAuth));

        response.TokenType.ShouldBe("Bearer");
        response.AccessToken.ShouldNotBeNullOrWhiteSpace();
        response.RefreshToken.ShouldBeNull();
        response.IdToken.ShouldBeNull();
        response.Scope.ShouldBe("api:read");

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        jwt.Subject.ShouldBe(clientId);
        jwt.Claims.Single(c => c.Type == "client_id").Value.ShouldBe(clientId);
        jwt.Claims.Single(c => c.Type == "scope").Value.ShouldBe("api:read");
    }

    private static Action<IContainer> AsUser(Guid userId, string userName, IReadOnlyList<string>? scopes = null)
    {
        return container => container.RegisterInstance<ICurrentUser>(
            new IntegrationTestUser
            {
                Id = userId,
                UserName = userName,
                Scopes = scopes ?? [],
                IsAuthenticated = true
            },
            IfAlreadyRegistered.Replace);
    }

    private static string ComputeS256(string verifier)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string? ExtractQueryParam(string url, string name)
    {
        var query = new Uri(url).Query.TrimStart('?');
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = pair.IndexOf('=');
            if (idx <= 0)
                continue;

            var key = Uri.UnescapeDataString(pair[..idx]);
            if (string.Equals(key, name, StringComparison.Ordinal))
                return Uri.UnescapeDataString(pair[(idx + 1)..]);
        }

        return null;
    }
}
