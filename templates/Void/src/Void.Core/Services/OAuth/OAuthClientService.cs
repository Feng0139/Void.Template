using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Void.Core.Caching.OAuth;
using Void.Core.Cryptography.Encryption;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Mappings;
using Void.Core.Middlewares.UnitOfWork;
using Void.Core.Options;
using Void.Core.Persistence.Db;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Account;
using Void.Core.Services.Identity;
using Void.Message.Commands.Account;
using Void.Message.Commands.OAuth;
using Void.Message.Dto.Account;
using Void.Message.Dto.OAuth;
using Void.Message.Enum.Account;
using Void.Message.Enum.Identity;

namespace Void.Core.Services.OAuth;

public interface IOAuthClientService
{
    Task<OAuthAuthorizationResult> AuthorizeAsync(
        string provider, OAuthFlow flow, CancellationToken cancellationToken = default);

    Task<OAuthCallbackResult> CallbackAsync(
        string provider, OAuthCallbackContext context, CancellationToken cancellationToken = default);

    Task<AuthTokenDto> ExchangeAsync(string code, CancellationToken cancellationToken = default);

    Task<UserAccountDto> RegisterAsync(
        OAuthRegisterCommand command, CancellationToken cancellationToken = default);

    Task BindAsync(OAuthBindCommand command, CancellationToken cancellationToken = default);

    Task UnlinkAsync(OAuthUnlinkCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OAuthBindingDto>> GetMyBindingsAsync(CancellationToken cancellationToken = default);

    Task<OAuthBindingIdentityDto> ResolveBindingAsync(
        string provider, string providerUserId, CancellationToken cancellationToken = default);

    Task<OAuthBindingIdentityDto> GetUserBindingAsync(
        Guid accountId, string provider, CancellationToken cancellationToken = default);

    Task<OAuthProviderTokenDto> GetValidTokenAsync(
        Guid accountId, string provider, bool forceRefresh = false, CancellationToken cancellationToken = default);
}

public sealed class OAuthClientService(
    IEnumerable<IOAuthProvider> providers,
    IOAuthStateStore stateStore,
    IOAuthRegistrationStore registrationStore,
    IOAuthExchangeStore exchangeStore,
    IAccountService accountService,
    ITokenService tokenService,
    ISecretEncryptor secretEncryptor,
    IDbSqlExecutor dbSqlExecutor,
    IRepository<UserAccountOAuthBinding> bindingRepository,
    IUnitOfWorkExecutionContext unitOfWorkExecutionContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IOptions<OAuthOptions> options,
    IStringLocalizer<ErrorMessages> localizer)
    : IOAuthClientService, IScopedDependency
{
    public Task<OAuthAuthorizationResult> AuthorizeAsync(
        string provider, OAuthFlow flow, CancellationToken cancellationToken = default)
    {
        var oauthProvider = GetProvider(provider);
        var accountId = flow == OAuthFlow.Bind
            ? currentUser.Id
            : null;

        if (flow == OAuthFlow.Bind && accountId is null)
            throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");

        var codeVerifier = CreateCodeVerifier();
        var codeChallenge = CreateCodeChallenge(codeVerifier);

        return AuthorizeCoreAsync(
            oauthProvider, flow, accountId, codeVerifier, codeChallenge, cancellationToken);
    }

    public async Task<OAuthCallbackResult> CallbackAsync(
        string provider, OAuthCallbackContext context, CancellationToken cancellationToken = default)
    {
        var state = await stateStore.TakeAsync(context.State, cancellationToken)
            ?? throw new AuthenticationException(localizer.GetError("OAUTH_STATE_INVALID"), "OAUTH_STATE_INVALID");

        if (!string.Equals(state.Provider, provider, StringComparison.OrdinalIgnoreCase))
            throw new AuthenticationException(
                localizer.GetError("OAUTH_PROVIDER_MISMATCH"), "OAUTH_PROVIDER_MISMATCH");

        var oauthProvider = GetProvider(provider);
        var redirectUri = string.IsNullOrWhiteSpace(context.RedirectUri)
            ? options.Value.Client.RedirectUri
            : context.RedirectUri;

        var userInfo = await oauthProvider.ExchangeCodeAsync(
            new OAuthCallbackContext(
                context.Code,
                context.State,
                state.CodeVerifier,
                redirectUri),
            cancellationToken);

        var normalizedProvider = oauthProvider.Name.ToLowerInvariant();
        var binding = await bindingRepository
            .Query()
            .SingleOrDefaultAsync(
                item => item.Provider.ToLower() == normalizedProvider
                        && item.ProviderUserId == userInfo.ProviderUserId,
                cancellationToken);

        if (binding is not null)
        {
            if (state.Flow == OAuthFlow.Bind && state.AccountId != binding.AccountId)
                throw new ConflictException(
                    localizer.GetError("OAUTH_ALREADY_BOUND"), "OAUTH_ALREADY_BOUND");

            var account = await accountService.FindByIdAsync(binding.AccountId, cancellationToken)
                ?? throw new AuthenticationException(localizer.GetError("ACCOUNT_NOT_FOUND"), "ACCOUNT_NOT_FOUND");

            if (account.Status != AccountStatus.Active)
                throw new AuthenticationException(localizer.GetError("ACCOUNT_DISABLED"), "ACCOUNT_DISABLED");

            ApplyUserInfoToBinding(binding, userInfo);

            if (state.Flow == OAuthFlow.Bind)
                return new OAuthCallbackResult(false, null, null, null);

            var token = await tokenService.CreateTokensAsync(account, cancellationToken);
            var exchangeCode = exchangeStore.GenerateCode();
            unitOfWorkExecutionContext.EnqueueAfterCommit(ct => exchangeStore.StoreAsync(exchangeCode, token, ct));

            return new OAuthCallbackResult(false, null, exchangeCode, null);
        }

        if (state.Flow == OAuthFlow.Bind)
        {
            if (state.AccountId is null)
                throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");

            await UpsertBindingAsync(
                state.AccountId.Value, oauthProvider.Name, userInfo, cancellationToken);
            return new OAuthCallbackResult(false, null, null, null);
        }

        var registrationCode = await registrationStore.CreateAsync(userInfo, cancellationToken);
        return new OAuthCallbackResult(true, registrationCode, null, null);
    }

    public async Task<AuthTokenDto> ExchangeAsync(string code, CancellationToken cancellationToken = default)
    {
        return await exchangeStore.TakeAsync(code, cancellationToken)
            ?? throw new AuthenticationException(
                localizer.GetError("OAUTH_EXCHANGE_INVALID"), "OAUTH_EXCHANGE_INVALID");
    }

    public async Task<UserAccountDto> RegisterAsync(
        OAuthRegisterCommand command, CancellationToken cancellationToken = default)
    {
        var registration = await registrationStore
            .TakeAsync(command.RegistrationCode, cancellationToken)
            ?? throw new AuthenticationException(
                localizer.GetError("OAUTH_REGISTRATION_INVALID"), "OAUTH_REGISTRATION_INVALID");

        try
        {
            var account = await accountService.RegisterAsync(
                new RegisterAccountCommand(
                    command.UserName,
                    CreateRandomPassword(),
                    command.Email),
                cancellationToken);

            await CreateBindingFromRegistrationAsync(account.Id, registration, cancellationToken);

            return AccountMapper.ToDto(account);
        }
        catch (ConflictException)
        {
            // Keep the registration ticket usable if the chosen username/email conflicted.
            await registrationStore.RestoreAsync(registration, CancellationToken.None);
            throw;
        }
    }

    public async Task BindAsync(OAuthBindCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = currentUser.Id
            ?? throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");

        var state = await stateStore.TakeAsync(command.State, cancellationToken)
            ?? throw new AuthenticationException(localizer.GetError("OAUTH_STATE_INVALID"), "OAUTH_STATE_INVALID");

        if (!string.Equals(state.Provider, command.Provider, StringComparison.OrdinalIgnoreCase))
            throw new AuthenticationException(
                localizer.GetError("OAUTH_PROVIDER_MISMATCH"), "OAUTH_PROVIDER_MISMATCH");

        if (state.Flow != OAuthFlow.Bind || state.AccountId != accountId)
            throw new AuthenticationException(localizer.GetError("OAUTH_BIND_INVALID"), "OAUTH_BIND_INVALID");

        var provider = GetProvider(command.Provider);
        var userInfo = await provider.ExchangeCodeAsync(
            new OAuthCallbackContext(
                command.Code,
                command.State,
                state.CodeVerifier,
                options.Value.Client.RedirectUri),
            cancellationToken);

        await UpsertBindingAsync(accountId, provider.Name, userInfo, cancellationToken);
    }

    public async Task UnlinkAsync(OAuthUnlinkCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = currentUser.Id
            ?? throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");

        var normalizedProvider = command.Provider.Trim().ToLowerInvariant();
        var bindings = await bindingRepository
            .Query()
            .Where(item => item.AccountId == accountId && item.Provider.ToLower() == normalizedProvider)
            .ToListAsync(cancellationToken);

        if (bindings.Count > 0)
            await bindingRepository.DeleteManyAsync(bindings, cancellationToken);
    }

    public async Task<IReadOnlyList<OAuthBindingDto>> GetMyBindingsAsync(CancellationToken cancellationToken = default)
    {
        var accountId = currentUser.Id
            ?? throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");

        var bindings = await bindingRepository
            .QueryNoTracking()
            .Where(item => item.AccountId == accountId)
            .OrderBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return bindings
            .Select(item => new OAuthBindingDto(
                item.Id,
                item.Provider,
                item.ProviderUserId,
                item.DisplayName,
                item.Email,
                item.Scope,
                !string.IsNullOrWhiteSpace(item.AccessToken),
                !string.IsNullOrWhiteSpace(item.RefreshToken),
                item.AccessTokenExpiresAt,
                item.CreatedAt,
                item.UpdatedAt))
            .ToArray();
    }

    public async Task<OAuthBindingIdentityDto> ResolveBindingAsync(
        string provider, string providerUserId, CancellationToken cancellationToken = default)
    {
        var normalizedProvider = provider.Trim().ToLowerInvariant();
        var normalizedUserId = providerUserId.Trim();

        var binding = await bindingRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                item => item.Provider.ToLower() == normalizedProvider
                        && item.ProviderUserId == normalizedUserId,
                cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("OAUTH_BINDING_NOT_FOUND"), "OAUTH_BINDING_NOT_FOUND");

        return new OAuthBindingIdentityDto(
            binding.AccountId,
            binding.Provider,
            binding.ProviderUserId,
            binding.DisplayName,
            binding.Email,
            binding.Scope,
            binding.ExtraData);
    }

    public async Task<OAuthBindingIdentityDto> GetUserBindingAsync(
        Guid accountId, string provider, CancellationToken cancellationToken = default)
    {
        var normalizedProvider = provider.Trim().ToLowerInvariant();

        var binding = await bindingRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                item => item.AccountId == accountId
                        && item.Provider.ToLower() == normalizedProvider,
                cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("OAUTH_BINDING_NOT_FOUND"), "OAUTH_BINDING_NOT_FOUND");

        return new OAuthBindingIdentityDto(
            binding.AccountId,
            binding.Provider,
            binding.ProviderUserId,
            binding.DisplayName,
            binding.Email,
            binding.Scope,
            binding.ExtraData);
    }

    public async Task<OAuthProviderTokenDto> GetValidTokenAsync(
        Guid accountId, string provider, bool forceRefresh = false, CancellationToken cancellationToken = default)
    {
        var normalizedProvider = provider.Trim().ToLowerInvariant();
        var snapshot = await bindingRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                item => item.AccountId == accountId && item.Provider.ToLower() == normalizedProvider,
                cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("OAUTH_BINDING_NOT_FOUND"), "OAUTH_BINDING_NOT_FOUND");

        if (string.IsNullOrWhiteSpace(snapshot.AccessToken))
            throw new NotFoundException(
                localizer.GetError("OAUTH_TOKEN_NOT_AVAILABLE"), "OAUTH_TOKEN_NOT_AVAILABLE");

        var now = timeProvider.GetUtcNow();
        var skew = TimeSpan.FromSeconds(Math.Max(0, options.Value.Client.TokenRefreshSkewSeconds));
        var needsRefresh = NeedsTokenRefresh(snapshot, now, skew, forceRefresh);
        var needsReencrypt = NeedsSecretReencrypt(snapshot);

        // Lock-free fast path when the stored access token is valid and already encrypted with the active key.
        if (!needsRefresh && !needsReencrypt)
        {
            var plainAccessToken = secretEncryptor.Decrypt(snapshot.AccessToken, OAuthTokenPurposes.AccessToken);
            return ToProviderTokenDto(snapshot, plainAccessToken);
        }

        // Serialize concurrent refreshes for the same (account, provider) so rotating refresh tokens are not raced.
        var lockKey = $"oauth_token_refresh:{accountId:D}:{normalizedProvider}";
        await dbSqlExecutor.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtext({lockKey}))",
            cancellationToken);

        var binding = await bindingRepository
            .Query()
            .SingleOrDefaultAsync(
                item => item.AccountId == accountId && item.Provider.ToLower() == normalizedProvider,
                cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("OAUTH_BINDING_NOT_FOUND"), "OAUTH_BINDING_NOT_FOUND");

        if (string.IsNullOrWhiteSpace(binding.AccessToken))
            throw new NotFoundException(
                localizer.GetError("OAUTH_TOKEN_NOT_AVAILABLE"), "OAUTH_TOKEN_NOT_AVAILABLE");

        now = timeProvider.GetUtcNow();
        needsRefresh = NeedsTokenRefresh(binding, now, skew, forceRefresh);

        if (!needsRefresh)
        {
            var plainAccessToken = ReencryptIfNeeded(binding);
            return ToProviderTokenDto(binding, plainAccessToken);
        }

        var isHardExpired = binding.AccessTokenExpiresAt.HasValue && binding.AccessTokenExpiresAt.Value <= now;
        var hasUsableRefreshToken = !string.IsNullOrWhiteSpace(binding.RefreshToken)
                                    && (!binding.RefreshTokenExpiresAt.HasValue
                                        || binding.RefreshTokenExpiresAt.Value > now);

        if (!hasUsableRefreshToken)
        {
            if (!isHardExpired && !forceRefresh)
            {
                var plainAccessToken = ReencryptIfNeeded(binding);
                return ToProviderTokenDto(binding, plainAccessToken);
            }

            throw new AuthenticationException(
                localizer.GetError("OAUTH_TOKEN_EXPIRED"), "OAUTH_TOKEN_EXPIRED");
        }

        var oauthProvider = GetProvider(binding.Provider);
        var plainRefreshToken = secretEncryptor.Decrypt(binding.RefreshToken!, OAuthTokenPurposes.RefreshToken);

        OAuthTokenInfo refreshed;
        try
        {
            refreshed = await oauthProvider.RefreshTokenAsync(plainRefreshToken, cancellationToken);
        }
        catch (NotSupportedException)
        {
            if (!isHardExpired && !forceRefresh)
            {
                var plainAccessToken = ReencryptIfNeeded(binding);
                return ToProviderTokenDto(binding, plainAccessToken);
            }

            throw new AuthenticationException(
                localizer.GetError("OAUTH_TOKEN_REFRESH_UNSUPPORTED", binding.Provider),
                "OAUTH_TOKEN_REFRESH_UNSUPPORTED");
        }

        if (string.IsNullOrWhiteSpace(refreshed.AccessToken))
            throw new AuthenticationException(
                localizer.GetError("OAUTH_TOKEN_NOT_AVAILABLE"), "OAUTH_TOKEN_NOT_AVAILABLE");

        ApplyTokenToBinding(binding, refreshed);

        // If the provider did not rotate the refresh token, still re-encrypt it when key rotation occurred.
        if (string.IsNullOrWhiteSpace(refreshed.RefreshToken)
            && !string.IsNullOrWhiteSpace(binding.RefreshToken)
            && secretEncryptor.NeedsReencrypt(binding.RefreshToken))
        {
            binding.RefreshToken = secretEncryptor.Encrypt(plainRefreshToken, OAuthTokenPurposes.RefreshToken);
        }

        return ToProviderTokenDto(binding, refreshed.AccessToken);
    }

    private async Task<OAuthAuthorizationResult> AuthorizeCoreAsync(
        IOAuthProvider provider,
        OAuthFlow flow,
        Guid? accountId,
        string codeVerifier,
        string codeChallenge,
        CancellationToken cancellationToken)
    {
        var state = await stateStore.CreateAsync(
            provider.Name,
            flow,
            accountId,
            codeVerifier,
            TimeSpan.FromMinutes(10),
            cancellationToken);

        return await provider.BuildAuthorizationAsync(
            new OAuthAuthorizationContext(
                state.State,
                codeChallenge,
                options.Value.Client.RedirectUri),
            cancellationToken);
    }

    private async Task UpsertBindingAsync(
        Guid accountId,
        string provider,
        OAuthUserInfo userInfo,
        CancellationToken cancellationToken)
    {
        var normalizedProvider = provider.Trim().ToLowerInvariant();
        var matchingBindings = await bindingRepository
            .Query()
            .Where(item => item.Provider.ToLower() == normalizedProvider
                           && (item.ProviderUserId == userInfo.ProviderUserId || item.AccountId == accountId))
            .ToListAsync(cancellationToken);

        if (matchingBindings.Count > 0)
        {
            var existing = matchingBindings.SingleOrDefault(
                item => item.AccountId == accountId && item.ProviderUserId == userInfo.ProviderUserId);

            if (existing is null || matchingBindings.Count > 1)
                throw new ConflictException(
                    localizer.GetError("OAUTH_ALREADY_BOUND"), "OAUTH_ALREADY_BOUND");

            ApplyUserInfoToBinding(existing, userInfo);
            return;
        }

        var binding = new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            Provider = provider,
            ProviderUserId = userInfo.ProviderUserId,
            DisplayName = userInfo.DisplayName,
            Email = userInfo.Email
        };

        ApplyTokenToBinding(binding, userInfo.Token);

        await bindingRepository.InsertAsync(binding, cancellationToken);
    }

    private async Task CreateBindingFromRegistrationAsync(
        Guid accountId,
        OAuthRegistration registration,
        CancellationToken cancellationToken)
    {
        var normalizedProvider = registration.Provider.Trim().ToLowerInvariant();
        var exists = await bindingRepository.AnyAsync(
            item => item.Provider.ToLower() == normalizedProvider
                    && (item.ProviderUserId == registration.ProviderUserId || item.AccountId == accountId),
            cancellationToken);

        if (exists)
            throw new ConflictException(
                localizer.GetError("OAUTH_ALREADY_BOUND"), "OAUTH_ALREADY_BOUND");

        await bindingRepository.InsertAsync(
            new UserAccountOAuthBinding
            {
                Id = Guid.NewGuid(),
                AccountId = accountId,
                Provider = registration.Provider,
                ProviderUserId = registration.ProviderUserId,
                DisplayName = registration.DisplayName,
                Email = registration.Email,
                AccessToken = registration.EncryptedAccessToken,
                AccessTokenExpiresAt = registration.AccessTokenExpiresAt,
                RefreshToken = registration.EncryptedRefreshToken,
                RefreshTokenExpiresAt = registration.RefreshTokenExpiresAt,
                Scope = registration.Scope,
                ExtraData = registration.ExtraData
            },
            cancellationToken);
    }

    private void ApplyUserInfoToBinding(UserAccountOAuthBinding binding, OAuthUserInfo userInfo)
    {
        if (!string.IsNullOrWhiteSpace(userInfo.DisplayName))
            binding.DisplayName = userInfo.DisplayName;

        if (!string.IsNullOrWhiteSpace(userInfo.Email))
            binding.Email = userInfo.Email;

        ApplyTokenToBinding(binding, userInfo.Token);
    }

    private void ApplyTokenToBinding(UserAccountOAuthBinding binding, OAuthTokenInfo? token)
    {
        if (token is null)
            return;

        if (!string.IsNullOrWhiteSpace(token.AccessToken))
        {
            binding.AccessToken = secretEncryptor.Encrypt(token.AccessToken, OAuthTokenPurposes.AccessToken);
            binding.AccessTokenExpiresAt = token.AccessTokenExpiresAt;
        }

        // Preserve an existing refresh token when a provider omits refresh_token on re-login or token refresh.
        if (!string.IsNullOrWhiteSpace(token.RefreshToken))
        {
            binding.RefreshToken = secretEncryptor.Encrypt(token.RefreshToken, OAuthTokenPurposes.RefreshToken);
            binding.RefreshTokenExpiresAt = token.RefreshTokenExpiresAt;
        }

        if (token.Scope is not null)
            binding.Scope = token.Scope;

        if (token.ExtraData is not null)
            binding.ExtraData = token.ExtraData;
    }

    private string ReencryptIfNeeded(UserAccountOAuthBinding binding)
    {
        var plainAccessToken = secretEncryptor.Decrypt(binding.AccessToken!, OAuthTokenPurposes.AccessToken);
        if (secretEncryptor.NeedsReencrypt(binding.AccessToken!))
            binding.AccessToken = secretEncryptor.Encrypt(plainAccessToken, OAuthTokenPurposes.AccessToken);

        if (!string.IsNullOrWhiteSpace(binding.RefreshToken)
            && secretEncryptor.NeedsReencrypt(binding.RefreshToken))
        {
            var plainRefreshToken = secretEncryptor.Decrypt(binding.RefreshToken, OAuthTokenPurposes.RefreshToken);
            binding.RefreshToken = secretEncryptor.Encrypt(plainRefreshToken, OAuthTokenPurposes.RefreshToken);
        }

        return plainAccessToken;
    }

    private bool NeedsSecretReencrypt(UserAccountOAuthBinding binding)
    {
        return (!string.IsNullOrWhiteSpace(binding.AccessToken) && secretEncryptor.NeedsReencrypt(binding.AccessToken))
               || (!string.IsNullOrWhiteSpace(binding.RefreshToken) && secretEncryptor.NeedsReencrypt(binding.RefreshToken));
    }

    private static bool NeedsTokenRefresh(
        UserAccountOAuthBinding binding, DateTimeOffset now, TimeSpan skew, bool forceRefresh)
    {
        if (forceRefresh)
            return true;

        return binding.AccessTokenExpiresAt.HasValue
               && binding.AccessTokenExpiresAt.Value <= now.Add(skew);
    }

    private static OAuthProviderTokenDto ToProviderTokenDto(
        UserAccountOAuthBinding binding, string plainAccessToken)
    {
        return new OAuthProviderTokenDto(
            binding.AccountId,
            binding.Provider,
            binding.ProviderUserId,
            plainAccessToken,
            binding.AccessTokenExpiresAt,
            binding.Scope,
            binding.ExtraData);
    }

    private IOAuthProvider GetProvider(string provider)
    {
        return providers.FirstOrDefault(
                   item => string.Equals(item.Name, provider, StringComparison.OrdinalIgnoreCase))
               ?? throw new AuthenticationException(
                   localizer.GetError("OAUTH_PROVIDER_UNSUPPORTED", provider),
                   "OAUTH_PROVIDER_UNSUPPORTED");
    }

    private static string CreateCodeVerifier()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string CreateCodeChallenge(string codeVerifier)
    {
        return Convert.ToBase64String(
                SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string CreateRandomPassword()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    }
}
