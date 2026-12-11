using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Void.Core.Caching.OAuthServer;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Middlewares.UnitOfWork;
using Void.Core.Options;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Entities.OAuthServer;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Account;
using Void.Core.Services.Identity;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;
using Void.Message.Enum.Account;
using Void.Message.Enum.OAuthServer;
using Void.Message.Requests.OAuthServer;

namespace Void.Core.Services.OAuth;

public interface IOAuthServerService
{
    Task<string> InitiateAuthorizeAsync(
        OAuthInitiateAuthorizeCommand command, CancellationToken cancellationToken = default);

    Task<OAuthAuthorizeContextDto> GetAuthorizeContextAsync(
        GetOAuthAuthorizeContextQuery query, CancellationToken cancellationToken = default);

    Task<OAuthAuthorizeDecisionResultDto> ApproveAuthorizeAsync(
        ApproveOAuthAuthorizeCommand command, CancellationToken cancellationToken = default);

    Task<OAuthAuthorizeDecisionResultDto> DenyAuthorizeAsync(
        DenyOAuthAuthorizeCommand command, CancellationToken cancellationToken = default);

    Task<OAuthTokenResponse> ExchangeTokenAsync(
        OAuthTokenExchangeCommand command, CancellationToken cancellationToken = default);

    Task RevokeTokenAsync(OAuthTokenRevokeCommand command, CancellationToken cancellationToken = default);

    Task<OAuthUserInfoResponse> GetUserInfoAsync(
        GetOAuthUserInfoQuery query, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OAuthUserConsentDto>> GetMyConsentsAsync(CancellationToken cancellationToken = default);

    Task RevokeConsentAsync(RevokeOAuthConsentCommand command, CancellationToken cancellationToken = default);
}

public sealed class OAuthServerService(
    IOAuthAppService appService,
    IOAuthAuthorizeRequestStore requestStore,
    IOAuthAuthorizationCodeStore codeStore,
    IAccountService accountService,
    ITokenService tokenService,
    IRepository<OAuthUserConsent> consentRepository,
    IRepository<OAuthRefreshToken> refreshTokenRepository,
    IUnitOfWorkExecutionContext unitOfWorkExecutionContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IOptions<OAuthOptions> options,
    IStringLocalizer<ErrorMessages> localizer)
    : IOAuthServerService, IScopedDependency
{
    public async Task<string> InitiateAuthorizeAsync(
        OAuthInitiateAuthorizeCommand input, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.ClientId))
            throw new OAuthServerException(OAuthServerConstants.Errors.InvalidRequest, "client_id is required.");

        var client = await appService.FindActiveByClientIdAsync(input.ClientId.Trim(), cancellationToken)
            ?? throw new OAuthServerException(OAuthServerConstants.Errors.InvalidClient, "Unknown or inactive client.");

        var allowLoopbackDynamicPorts = options.Value.Server.DynamicClientRegistration.AllowLoopbackDynamicPorts;
        if (string.IsNullOrWhiteSpace(input.RedirectUri)
            || !IsRedirectUriMatched(client.RedirectUris, input.RedirectUri, allowLoopbackDynamicPorts))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidRequest,
                "redirect_uri is missing or does not match a registered URI.");
        }

        var redirectUri = input.RedirectUri;

        if (!string.Equals(input.ResponseType, OAuthServerConstants.ResponseTypes.Code, StringComparison.Ordinal))
        {
            return BuildRedirectUrl(
                redirectUri,
                ("error", OAuthServerConstants.Errors.UnsupportedResponseType),
                ("error_description", "Only response_type=code is supported."),
                ("state", input.State));
        }

        if (!client.AllowedGrantTypes.Contains(OAuthServerConstants.GrantTypes.AuthorizationCode, StringComparer.Ordinal))
        {
            return BuildRedirectUrl(
                redirectUri,
                ("error", OAuthServerConstants.Errors.UnauthorizedClient),
                ("error_description", "Client is not authorized for authorization_code grant."),
                ("state", input.State));
        }

        var requestedScopes = ParseScopes(input.Scope);
        if (requestedScopes.Count == 0)
            requestedScopes = client.AllowedScopes;

        if (requestedScopes.Count == 0
            || requestedScopes.Any(scope => !client.AllowedScopes.Contains(scope, StringComparer.Ordinal)))
        {
            return BuildRedirectUrl(
                redirectUri,
                ("error", OAuthServerConstants.Errors.InvalidScope),
                ("error_description", "One or more requested scopes are invalid or not allowed for this client."),
                ("state", input.State));
        }

        var pkceRequired = client.RequirePkce || client.ClientType == OAuthClientType.Public;
        if (pkceRequired && string.IsNullOrWhiteSpace(input.CodeChallenge))
        {
            return BuildRedirectUrl(
                redirectUri,
                ("error", OAuthServerConstants.Errors.InvalidRequest),
                ("error_description", "code_challenge is required for this client."),
                ("state", input.State));
        }

        if (!string.IsNullOrWhiteSpace(input.CodeChallenge)
            && !string.Equals(input.CodeChallengeMethod, OAuthServerConstants.CodeChallengeMethods.S256, StringComparison.Ordinal))
        {
            return BuildRedirectUrl(
                redirectUri,
                ("error", OAuthServerConstants.Errors.InvalidRequest),
                ("error_description", "Only code_challenge_method=S256 is supported."),
                ("state", input.State));
        }

        if (!TryNormalizeResource(input.Resource, out var resource))
        {
            return BuildRedirectUrl(
                redirectUri,
                ("error", OAuthServerConstants.Errors.InvalidTarget),
                ("error_description", "The requested resource indicator is invalid or not allowed."),
                ("state", input.State));
        }

        if (string.IsNullOrWhiteSpace(options.Value.Server.AuthorizeUiUrl))
            throw new InvalidOperationException("OAuth:Server:AuthorizeUiUrl must be configured.");

        var ttl = TimeSpan.FromSeconds(Math.Max(60, options.Value.Server.AuthorizeRequestExpireSeconds));
        var pendingRequest = await requestStore.CreateAsync(
            client.ClientId,
            redirectUri,
            requestedScopes,
            input.State,
            input.CodeChallenge,
            string.IsNullOrWhiteSpace(input.CodeChallenge) ? null : OAuthServerConstants.CodeChallengeMethods.S256,
            input.Nonce,
            ttl,
            resource,
            cancellationToken);

        return BuildRedirectUrl(options.Value.Server.AuthorizeUiUrl, ("request_id", pendingRequest.RequestId));
    }

    public async Task<OAuthAuthorizeContextDto> GetAuthorizeContextAsync(
        GetOAuthAuthorizeContextQuery query, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var pending = await requestStore.GetAsync(query.RequestId, cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("OAUTH_AUTHORIZE_REQUEST_INVALID"), "OAUTH_AUTHORIZE_REQUEST_INVALID");

        var client = await appService.FindActiveByClientIdAsync(pending.ClientId, cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("OAUTH_CLIENT_NOT_FOUND"), "OAUTH_CLIENT_NOT_FOUND");

        var now = timeProvider.GetUtcNow();
        var existingConsent = await consentRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                item => item.AccountId == accountId
                        && item.ClientId == client.ClientId
                        && (item.ExpiresAt == null || item.ExpiresAt > now),
                cancellationToken);

        var canAutoApprove = !client.RequireConsent
            || (existingConsent is not null
                && pending.Scopes.All(scope => existingConsent.Scopes.Contains(scope, StringComparer.Ordinal)));

        return new OAuthAuthorizeContextDto(
            pending.RequestId,
            client.ClientId,
            client.Name,
            client.Description,
            pending.Scopes,
            canAutoApprove,
            client.IsDynamic,
            pending.RedirectUri);
    }

    public async Task<OAuthAuthorizeDecisionResultDto> ApproveAuthorizeAsync(
        ApproveOAuthAuthorizeCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var account = await accountService.FindByIdAsync(accountId, cancellationToken)
            ?? throw new AuthenticationException(localizer.GetError("ACCOUNT_NOT_FOUND"), "ACCOUNT_NOT_FOUND");

        if (account.Status != AccountStatus.Active)
            throw new AuthenticationException(localizer.GetError("ACCOUNT_DISABLED"), "ACCOUNT_DISABLED");

        var pending = await requestStore.TakeAsync(command.RequestId, cancellationToken)
            ?? throw new AuthenticationException(
                localizer.GetError("OAUTH_AUTHORIZE_REQUEST_INVALID"), "OAUTH_AUTHORIZE_REQUEST_INVALID");

        var client = await appService.FindActiveByClientIdAsync(pending.ClientId, cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("OAUTH_CLIENT_NOT_FOUND"), "OAUTH_CLIENT_NOT_FOUND");

        var grantedScopes = command.GrantedScopes is { Count: > 0 }
            ? command.GrantedScopes
                .Where(scope => !string.IsNullOrWhiteSpace(scope))
                .Select(scope => scope.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToArray()
            : pending.Scopes.ToArray();

        if (grantedScopes.Length == 0
            || grantedScopes.Any(scope => !pending.Scopes.Contains(scope, StringComparer.Ordinal)))
        {
            throw new AuthenticationException(
                localizer.GetError("OAUTH_SCOPE_INVALID"), "OAUTH_SCOPE_INVALID");
        }

        await UpsertConsentAsync(accountId, client.ClientId, grantedScopes, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var ttl = TimeSpan.FromSeconds(Math.Max(30, options.Value.Server.AuthorizationCodeExpireSeconds));
        var code = codeStore.GenerateCode();
        var record = new OAuthAuthorizationCode(
            code,
            client.ClientId,
            accountId,
            pending.RedirectUri,
            grantedScopes,
            pending.CodeChallenge,
            pending.CodeChallengeMethod,
            pending.Nonce,
            now,
            now,
            now.Add(ttl),
            pending.Resource);

        unitOfWorkExecutionContext.EnqueueAfterCommit(ct => codeStore.StoreAsync(record, ttl, ct));

        var callbackUrl = BuildRedirectUrl(
            pending.RedirectUri,
            ("code", code),
            ("state", pending.State));

        return new OAuthAuthorizeDecisionResultDto(callbackUrl);
    }

    public async Task<OAuthAuthorizeDecisionResultDto> DenyAuthorizeAsync(
        DenyOAuthAuthorizeCommand command, CancellationToken cancellationToken = default)
    {
        _ = RequireCurrentUserId();
        var pending = await requestStore.TakeAsync(command.RequestId, cancellationToken)
            ?? throw new AuthenticationException(
                localizer.GetError("OAUTH_AUTHORIZE_REQUEST_INVALID"), "OAUTH_AUTHORIZE_REQUEST_INVALID");

        var callbackUrl = BuildRedirectUrl(
            pending.RedirectUri,
            ("error", OAuthServerConstants.Errors.AccessDenied),
            ("error_description", "The user denied the authorization request."),
            ("state", pending.State));

        return new OAuthAuthorizeDecisionResultDto(callbackUrl);
    }

    public Task<OAuthTokenResponse> ExchangeTokenAsync(
        OAuthTokenExchangeCommand input, CancellationToken cancellationToken = default)
    {
        return input.GrantType switch
        {
            OAuthServerConstants.GrantTypes.AuthorizationCode => ExchangeAuthorizationCodeAsync(input, cancellationToken),
            OAuthServerConstants.GrantTypes.RefreshToken => ExchangeRefreshTokenAsync(input, cancellationToken),
            OAuthServerConstants.GrantTypes.ClientCredentials => ExchangeClientCredentialsAsync(input, cancellationToken),
            _ => throw new OAuthServerException(
                OAuthServerConstants.Errors.UnsupportedGrantType,
                "The requested grant_type is not supported.")
        };
    }

    public async Task RevokeTokenAsync(OAuthTokenRevokeCommand input, CancellationToken cancellationToken = default)
    {
        var client = await AuthenticateClientAsync(
            input.ClientId, input.ClientSecret, input.AuthorizationHeader, cancellationToken);

        if (string.IsNullOrWhiteSpace(input.Token))
            return;

        var tokenHash = HashToken(input.Token);
        var now = timeProvider.GetUtcNow();

        await refreshTokenRepository
            .Query()
            .Where(item => item.TokenHash == tokenHash && item.ClientId == client.ClientId && item.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.RevokedAt, now), cancellationToken);
    }

    public async Task<OAuthUserInfoResponse> GetUserInfoAsync(
        GetOAuthUserInfoQuery query, CancellationToken cancellationToken = default)
    {
        var accountId = currentUser.Id
            ?? throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidToken,
                "Token subject is not a valid user identifier.",
                HttpStatusCode.Unauthorized);

        var scopes = currentUser.Scopes;
        if (!scopes.Contains(OAuthServerConstants.Scopes.OpenId, StringComparer.Ordinal))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InsufficientScope,
                "The 'openid' scope is required.",
                HttpStatusCode.Forbidden);
        }

        var account = await accountService.FindByIdAsync(accountId, cancellationToken);
        if (account is null || account.Status != AccountStatus.Active)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidToken,
                "Account is not found or not active.",
                HttpStatusCode.Unauthorized);
        }

        var includeProfile = scopes.Contains(OAuthServerConstants.Scopes.Profile, StringComparer.Ordinal);
        var includeEmail = scopes.Contains(OAuthServerConstants.Scopes.Email, StringComparer.Ordinal);

        return new OAuthUserInfoResponse(
            account.Id.ToString(),
            includeProfile ? account.UserName : null,
            includeEmail ? account.Email : null,
            includeEmail && account.Email is not null ? account.EmailVerifiedAt is not null : null);
    }

    public async Task<IReadOnlyList<OAuthUserConsentDto>> GetMyConsentsAsync(CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var now = timeProvider.GetUtcNow();
        var consents = await consentRepository
            .QueryNoTracking()
            .Where(item => item.AccountId == accountId && (item.ExpiresAt == null || item.ExpiresAt > now))
            .OrderByDescending(item => item.UpdatedAt ?? item.CreatedAt)
            .ToListAsync(cancellationToken);

        if (consents.Count == 0)
            return [];

        var clientIds = consents.Select(item => item.ClientId).Distinct(StringComparer.Ordinal).ToArray();
        var clientNames = await appService.GetClientNamesAsync(clientIds, cancellationToken);

        return consents
            .Select(item => new OAuthUserConsentDto(
                item.ClientId,
                clientNames.TryGetValue(item.ClientId, out var name) ? name : item.ClientId,
                item.Scopes,
                item.UpdatedAt ?? item.CreatedAt,
                item.ExpiresAt))
            .ToArray();
    }

    public async Task RevokeConsentAsync(RevokeOAuthConsentCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var clientId = command.ClientId.Trim();
        var now = timeProvider.GetUtcNow();

        var consents = await consentRepository
            .Query()
            .Where(item => item.AccountId == accountId && item.ClientId == clientId)
            .ToListAsync(cancellationToken);

        if (consents.Count > 0)
            await consentRepository.DeleteManyAsync(consents, cancellationToken);

        await refreshTokenRepository
            .Query()
            .Where(item => item.AccountId == accountId && item.ClientId == clientId && item.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.RevokedAt, now), cancellationToken);
    }

    private async Task<OAuthTokenResponse> ExchangeAuthorizationCodeAsync(
        OAuthTokenExchangeCommand input, CancellationToken cancellationToken)
    {
        var client = await AuthenticateClientAsync(
            input.ClientId, input.ClientSecret, input.AuthorizationHeader, cancellationToken);

        if (!client.AllowedGrantTypes.Contains(OAuthServerConstants.GrantTypes.AuthorizationCode, StringComparer.Ordinal))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.UnauthorizedClient,
                "Client is not authorized for authorization_code grant.");
        }

        if (string.IsNullOrWhiteSpace(input.Code))
            throw new OAuthServerException(OAuthServerConstants.Errors.InvalidRequest, "code is required.");

        var authCode = await codeStore.TakeAsync(input.Code, cancellationToken)
            ?? throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidGrant,
                "Authorization code is invalid or expired.");

        if (!string.Equals(authCode.ClientId, client.ClientId, StringComparison.Ordinal)
            || !string.Equals(authCode.RedirectUri, input.RedirectUri, StringComparison.Ordinal))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidGrant,
                "Authorization code does not match client_id or redirect_uri.");
        }

        var pkceRequired = client.RequirePkce
            || client.ClientType == OAuthClientType.Public
            || !string.IsNullOrWhiteSpace(authCode.CodeChallenge);

        if (pkceRequired)
        {
            if (string.IsNullOrWhiteSpace(input.CodeVerifier)
                || string.IsNullOrWhiteSpace(authCode.CodeChallenge)
                || !VerifyPkceS256(input.CodeVerifier, authCode.CodeChallenge))
            {
                throw new OAuthServerException(
                    OAuthServerConstants.Errors.InvalidGrant,
                    "PKCE code_verifier verification failed.");
            }
        }

        var requestedResource = RequireValidResource(input.Resource);
        if (authCode.Resource is not null && requestedResource is not null
            && !ResourcesEqual(authCode.Resource, requestedResource))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidTarget,
                "The requested resource does not match the authorized resource.");
        }

        var targetResource = requestedResource ?? authCode.Resource;
        var account = await RequireActiveAccountAsync(authCode.AccountId, cancellationToken);

        var accessLifetime = TimeSpan.FromMinutes(Math.Max(1, options.Value.Server.AccessTokenExpireMinutes));
        var accessToken = tokenService.CreateOAuthAccessToken(
            account.Id.ToString(),
            client.ClientId,
            authCode.Scopes,
            accessLifetime,
            account.UserName,
            targetResource);

        string? idToken = null;
        if (authCode.Scopes.Contains(OAuthServerConstants.Scopes.OpenId, StringComparer.Ordinal))
        {
            var idLifetime = TimeSpan.FromMinutes(Math.Max(1, options.Value.Server.IdTokenExpireMinutes));
            idToken = tokenService.CreateIdToken(
                account,
                client.ClientId,
                authCode.Scopes,
                authCode.AuthTime,
                idLifetime,
                authCode.Nonce);
        }

        string? refreshToken = null;
        if (authCode.Scopes.Contains(OAuthServerConstants.Scopes.OfflineAccess, StringComparer.Ordinal)
            && client.AllowedGrantTypes.Contains(OAuthServerConstants.GrantTypes.RefreshToken, StringComparer.Ordinal))
        {
            refreshToken = await CreateRefreshTokenAsync(
                client.ClientId, account.Id, authCode.Scopes, targetResource, cancellationToken);
        }

        if (client.IsDynamic)
            await appService.TouchLastUsedAsync(client.ClientId, cancellationToken);

        return new OAuthTokenResponse(
            accessToken,
            OAuthServerConstants.TokenTypes.Bearer,
            (int)accessLifetime.TotalSeconds,
            refreshToken,
            idToken,
            string.Join(' ', authCode.Scopes));
    }

    private async Task<OAuthTokenResponse> ExchangeRefreshTokenAsync(
        OAuthTokenExchangeCommand input, CancellationToken cancellationToken)
    {
        var client = await AuthenticateClientAsync(
            input.ClientId, input.ClientSecret, input.AuthorizationHeader, cancellationToken);

        if (!client.AllowedGrantTypes.Contains(OAuthServerConstants.GrantTypes.RefreshToken, StringComparer.Ordinal))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.UnauthorizedClient,
                "Client is not authorized for refresh_token grant.");
        }

        if (string.IsNullOrWhiteSpace(input.RefreshToken))
            throw new OAuthServerException(OAuthServerConstants.Errors.InvalidRequest, "refresh_token is required.");

        var tokenHash = HashToken(input.RefreshToken);
        var now = timeProvider.GetUtcNow();

        var revoked = await refreshTokenRepository
            .Query()
            .Where(item => item.TokenHash == tokenHash
                           && item.ClientId == client.ClientId
                           && item.RevokedAt == null
                           && item.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.RevokedAt, now), cancellationToken);

        if (revoked != 1)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidGrant,
                "Refresh token is invalid, expired, or already revoked.");
        }

        var existingToken = await refreshTokenRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.TokenHash == tokenHash, cancellationToken)
            ?? throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidGrant,
                "Refresh token is invalid.");

        var effectiveOriginalScopes = existingToken.Scopes
            .Where(scope => client.AllowedScopes.Contains(scope, StringComparer.Ordinal))
            .ToArray();

        var requestedScopes = ParseScopes(input.Scope);
        IReadOnlyList<string> grantedScopes;
        if (requestedScopes.Count == 0)
        {
            grantedScopes = effectiveOriginalScopes;
        }
        else
        {
            if (requestedScopes.Any(scope => !effectiveOriginalScopes.Contains(scope, StringComparer.Ordinal)))
            {
                throw new OAuthServerException(
                    OAuthServerConstants.Errors.InvalidScope,
                    "Requested scopes exceed the originally granted or currently allowed scopes.");
            }

            grantedScopes = requestedScopes;
        }

        if (grantedScopes.Count == 0)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidScope,
                "No allowed scopes remain for this refresh token.");
        }

        var requestedResource = RequireValidResource(input.Resource);
        if (existingToken.Resource is not null && requestedResource is not null
            && !ResourcesEqual(existingToken.Resource, requestedResource))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidTarget,
                "The requested resource does not match the refresh token resource.");
        }

        var targetResource = requestedResource ?? existingToken.Resource;
        var account = await RequireActiveAccountAsync(existingToken.AccountId, cancellationToken);

        var accessLifetime = TimeSpan.FromMinutes(Math.Max(1, options.Value.Server.AccessTokenExpireMinutes));
        var accessToken = tokenService.CreateOAuthAccessToken(
            account.Id.ToString(),
            client.ClientId,
            grantedScopes,
            accessLifetime,
            account.UserName,
            targetResource);

        string? idToken = null;
        if (grantedScopes.Contains(OAuthServerConstants.Scopes.OpenId, StringComparer.Ordinal))
        {
            var idLifetime = TimeSpan.FromMinutes(Math.Max(1, options.Value.Server.IdTokenExpireMinutes));
            idToken = tokenService.CreateIdToken(account, client.ClientId, grantedScopes, now, idLifetime);
        }

        var newRefreshToken = await CreateRefreshTokenAsync(
            client.ClientId, account.Id, effectiveOriginalScopes, targetResource, cancellationToken);

        if (client.IsDynamic)
            await appService.TouchLastUsedAsync(client.ClientId, cancellationToken);

        return new OAuthTokenResponse(
            accessToken,
            OAuthServerConstants.TokenTypes.Bearer,
            (int)accessLifetime.TotalSeconds,
            newRefreshToken,
            idToken,
            string.Join(' ', grantedScopes));
    }

    private async Task<OAuthTokenResponse> ExchangeClientCredentialsAsync(
        OAuthTokenExchangeCommand input, CancellationToken cancellationToken)
    {
        var client = await AuthenticateClientAsync(
            input.ClientId, input.ClientSecret, input.AuthorizationHeader, cancellationToken);

        if (client.ClientType != OAuthClientType.Confidential)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.UnauthorizedClient,
                "Public clients cannot use client_credentials grant.");
        }

        if (!client.AllowedGrantTypes.Contains(OAuthServerConstants.GrantTypes.ClientCredentials, StringComparer.Ordinal))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.UnauthorizedClient,
                "Client is not authorized for client_credentials grant.");
        }

        var requestedScopes = ParseScopes(input.Scope);
        IReadOnlyList<string> grantedScopes;
        if (requestedScopes.Count == 0)
        {
            grantedScopes = client.AllowedScopes
                .Where(scope => scope != OAuthServerConstants.Scopes.OpenId
                                && scope != OAuthServerConstants.Scopes.OfflineAccess)
                .ToArray();
        }
        else
        {
            if (requestedScopes.Any(scope =>
                    scope == OAuthServerConstants.Scopes.OpenId
                    || scope == OAuthServerConstants.Scopes.OfflineAccess
                    || !client.AllowedScopes.Contains(scope, StringComparer.Ordinal)))
            {
                throw new OAuthServerException(
                    OAuthServerConstants.Errors.InvalidScope,
                    "One or more requested scopes are not allowed for client_credentials grant.");
            }

            grantedScopes = requestedScopes;
        }

        var targetResource = RequireValidResource(input.Resource);
        var accessLifetime = TimeSpan.FromMinutes(Math.Max(1, options.Value.Server.AccessTokenExpireMinutes));
        var accessToken = tokenService.CreateOAuthAccessToken(
            client.ClientId,
            client.ClientId,
            grantedScopes,
            accessLifetime,
            resource: targetResource);

        return new OAuthTokenResponse(
            accessToken,
            OAuthServerConstants.TokenTypes.Bearer,
            (int)accessLifetime.TotalSeconds,
            Scope: grantedScopes.Count > 0 ? string.Join(' ', grantedScopes) : null);
    }

    private async Task<OAuthClient> AuthenticateClientAsync(
        string? formClientId, string? formClientSecret, string? authorizationHeader, CancellationToken cancellationToken)
    {
        var (clientId, clientSecret) = ResolveClientCredentials(formClientId, formClientSecret, authorizationHeader);

        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidClient,
                "Client authentication failed.",
                HttpStatusCode.Unauthorized);
        }

        var client = await appService.FindActiveByClientIdAsync(clientId.Trim(), cancellationToken);
        if (client is null || !appService.VerifySecret(client, clientSecret))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidClient,
                "Client authentication failed.",
                HttpStatusCode.Unauthorized);
        }

        return client;
    }

    private static (string? ClientId, string? ClientSecret) ResolveClientCredentials(
        string? formClientId, string? formClientSecret, string? authorizationHeader)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader)
            || !authorizationHeader.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            return (formClientId, formClientSecret);
        }

        if (!string.IsNullOrEmpty(formClientSecret))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidRequest,
                "Multiple client authentication methods must not be used in a single request.");
        }

        var encoded = authorizationHeader["Basic ".Length..].Trim();
        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
        }
        catch (FormatException)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidClient,
                "Malformed Basic authorization header.",
                HttpStatusCode.Unauthorized);
        }

        var separatorIndex = decoded.IndexOf(':');
        if (separatorIndex < 0)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidClient,
                "Malformed Basic authorization header.",
                HttpStatusCode.Unauthorized);
        }

        var basicClientId = Uri.UnescapeDataString(decoded[..separatorIndex]);
        var basicClientSecret = Uri.UnescapeDataString(decoded[(separatorIndex + 1)..]);

        if (!string.IsNullOrEmpty(formClientId)
            && !string.Equals(formClientId, basicClientId, StringComparison.Ordinal))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidRequest,
                "client_id in request body does not match Basic authorization header.");
        }

        return (basicClientId, basicClientSecret);
    }

    private async Task<UserAccount> RequireActiveAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await accountService.FindByIdAsync(accountId, cancellationToken);
        if (account is null || account.Status != AccountStatus.Active)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidGrant,
                "Account is not found or not active.");
        }

        return account;
    }

    private async Task UpsertConsentAsync(
        Guid accountId, string clientId, string[] grantedScopes, CancellationToken cancellationToken)
    {
        var existing = await consentRepository
            .Query()
            .SingleOrDefaultAsync(item => item.AccountId == accountId && item.ClientId == clientId, cancellationToken);

        if (existing is null)
        {
            await consentRepository.InsertAsync(
                new OAuthUserConsent
                {
                    Id = Guid.NewGuid(),
                    AccountId = accountId,
                    ClientId = clientId,
                    Scopes = grantedScopes
                },
                cancellationToken);
            return;
        }

        existing.Scopes = existing.Scopes
            .Concat(grantedScopes)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        existing.ExpiresAt = null;
    }

    private async Task<string> CreateRefreshTokenAsync(
        string clientId,
        Guid accountId,
        IReadOnlyList<string> scopes,
        string? resource,
        CancellationToken cancellationToken)
    {
        var plainToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        var now = timeProvider.GetUtcNow();
        await refreshTokenRepository.InsertAsync(
            new OAuthRefreshToken
            {
                Id = Guid.NewGuid(),
                ClientId = clientId,
                AccountId = accountId,
                TokenHash = HashToken(plainToken),
                Scopes = scopes.ToArray(),
                Resource = resource,
                ExpiresAt = now.AddDays(Math.Max(1, options.Value.Server.RefreshTokenExpireDays))
            },
            cancellationToken);

        return plainToken;
    }

    private string? RequireValidResource(string? rawResource)
    {
        if (!TryNormalizeResource(rawResource, out var resource))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidTarget,
                "The requested resource indicator is invalid or not allowed.");
        }

        return resource;
    }

    private bool TryNormalizeResource(string? rawResource, out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(rawResource))
            return true;

        var trimmed = rawResource.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed)
            || !string.IsNullOrEmpty(parsed.Fragment)
            || string.IsNullOrEmpty(parsed.Host)
            || (!parsed.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                && !parsed.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var allowedResources = options.Value.Server.AllowedResources;
        if (allowedResources.Length > 0
            && !allowedResources.Any(allowed => ResourcesEqual(allowed, trimmed)))
        {
            return false;
        }

        normalized = trimmed;
        return true;
    }

    private static bool ResourcesEqual(string left, string right)
    {
        return string.Equals(left.Trim().TrimEnd('/'), right.Trim().TrimEnd('/'), StringComparison.Ordinal);
    }

    private static bool IsRedirectUriMatched(
        IReadOnlyList<string> registeredUris, string requestedUri, bool allowLoopbackDynamicPorts)
    {
        if (registeredUris.Contains(requestedUri, StringComparer.Ordinal))
            return true;

        if (!allowLoopbackDynamicPorts
            || !Uri.TryCreate(requestedUri, UriKind.Absolute, out var requested)
            || !requested.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrEmpty(requested.Fragment)
            || !OAuthAppService.IsLoopbackHost(requested.Host))
        {
            return false;
        }

        foreach (var candidate in registeredUris)
        {
            if (!Uri.TryCreate(candidate, UriKind.Absolute, out var registered))
                continue;

            if (!registered.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrEmpty(registered.Fragment)
                || !OAuthAppService.IsLoopbackHost(registered.Host))
            {
                continue;
            }

            if (string.Equals(registered.Host.Trim('[', ']'), requested.Host.Trim('[', ']'), StringComparison.OrdinalIgnoreCase)
                && string.Equals(registered.AbsolutePath, requested.AbsolutePath, StringComparison.Ordinal)
                && string.Equals(registered.Query, requested.Query, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private Guid RequireCurrentUserId()
    {
        return currentUser.Id
            ?? throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");
    }

    private static IReadOnlyList<string> ParseScopes(string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope))
            return [];

        return scope
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static bool VerifyPkceS256(string codeVerifier, string expectedCodeChallenge)
    {
        if (codeVerifier.Length is < 43 or > 128)
            return false;

        foreach (var ch in codeVerifier)
        {
            var isValid = ch is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9')
                or '-' or '.' or '_' or '~';
            if (!isValid)
                return false;
        }

        var computed = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(computed),
            Encoding.ASCII.GetBytes(expectedCodeChallenge));
    }

    private static string HashToken(string token)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    private static string BuildRedirectUrl(string baseUrl, params (string Key, string? Value)[] parameters)
    {
        var builder = new StringBuilder(baseUrl);
        var hasQuery = baseUrl.Contains('?');

        foreach (var (key, value) in parameters)
        {
            if (string.IsNullOrEmpty(value))
                continue;

            builder.Append(hasQuery ? '&' : '?');
            hasQuery = true;
            builder.Append(Uri.EscapeDataString(key));
            builder.Append('=');
            builder.Append(Uri.EscapeDataString(value));
        }

        return builder.ToString();
    }
}
