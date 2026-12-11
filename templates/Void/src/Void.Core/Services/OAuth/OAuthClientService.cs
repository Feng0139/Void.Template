using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Void.Core.Caching.OAuth;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Mappings;
using Void.Core.Middlewares.UnitOfWork;
using Void.Core.Options;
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
}

public sealed class OAuthClientService(
    IEnumerable<IOAuthProvider> providers,
    IOAuthStateStore stateStore,
    IOAuthRegistrationStore registrationStore,
    IOAuthExchangeStore exchangeStore,
    IAccountService accountService,
    ITokenService tokenService,
    IRepository<UserAccountOAuthBinding> bindingRepository,
    IUnitOfWorkExecutionContext unitOfWorkExecutionContext,
    ICurrentUser currentUser,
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

            var token = await tokenService.CreateTokensAsync(account, cancellationToken);
            var exchangeCode = exchangeStore.GenerateCode();
            unitOfWorkExecutionContext.EnqueueAfterCommit(ct => exchangeStore.StoreAsync(exchangeCode, token, ct));

            return new OAuthCallbackResult(false, null, exchangeCode, null);
        }

        if (state.Flow == OAuthFlow.Bind)
        {
            if (state.AccountId is null)
                throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");

            await CreateBindingAsync(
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

            await CreateBindingAsync(account.Id, registration.Provider, new OAuthUserInfo(
                registration.Provider,
                registration.ProviderUserId,
                registration.UserName,
                registration.Email,
                registration.DisplayName,
                null), cancellationToken);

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

        await CreateBindingAsync(accountId, provider.Name, userInfo, cancellationToken);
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

    private async Task CreateBindingAsync(
        Guid accountId,
        string provider,
        OAuthUserInfo userInfo,
        CancellationToken cancellationToken)
    {
        var normalizedProvider = provider.Trim().ToLowerInvariant();
        var exists = await bindingRepository.AnyAsync(
            item => item.Provider.ToLower() == normalizedProvider
                    && (item.ProviderUserId == userInfo.ProviderUserId || item.AccountId == accountId),
            cancellationToken);

        if (exists)
            throw new ConflictException(
                localizer.GetError("OAUTH_ALREADY_BOUND"), "OAUTH_ALREADY_BOUND");

        await bindingRepository.InsertAsync(
            new UserAccountOAuthBinding
            {
                Id = Guid.NewGuid(),
                AccountId = accountId,
                Provider = provider,
                ProviderUserId = userInfo.ProviderUserId,
                DisplayName = userInfo.DisplayName,
                Email = userInfo.Email
            },
            cancellationToken);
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