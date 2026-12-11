using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using Shouldly;
using Void.Api.Controllers;
//#if (IncludeMcp)
using Void.Api.Mcp;
//#endif
using Void.Core.Extensions;
using Void.Core.Jobs;
using Void.Core.Options;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Identity;
using Void.Core.Services.OAuth;

namespace Void.UnitTest.Services.OAuth;

public sealed class McpOAuthDiscoveryFixture : UnitTestBase
{
    [Fact]
    public void JwksController_OpenIdConfiguration_IncludesRegistrationEndpointWhenDcrEnabled()
    {
        var controller = CreateJwksController(dcrEnabled: true);

        var result = controller.OpenIdConfiguration().ShouldBeOfType<OkObjectResult>();
        var payload = result.Value.ShouldBeAssignableTo<IDictionary<string, object>>()!;

        payload["issuer"].ShouldBe("https://auth.example.com");
        payload["authorization_endpoint"].ShouldBe("https://auth.example.com/oauth/authorize");
        payload["token_endpoint"].ShouldBe("https://auth.example.com/oauth/token");
        payload["registration_endpoint"].ShouldBe("https://auth.example.com/oauth/register");
    }

    [Fact]
    public void JwksController_OpenIdConfiguration_OmitsRegistrationEndpointWhenDcrDisabled()
    {
        var controller = CreateJwksController(dcrEnabled: false);

        var result = controller.OpenIdConfiguration().ShouldBeOfType<OkObjectResult>();
        var payload = result.Value.ShouldBeAssignableTo<IDictionary<string, object>>()!;

        payload.ContainsKey("registration_endpoint").ShouldBeFalse();
    }

//#if (IncludeMcp)
    [Fact]
    public void McpProtectedResourceMetadata_IssuerAndValidatorModes_ReturnExpectedAuthorizationServers()
    {
        var request = CreateRequest("https", "mcp.example.com");
        var mcpOptions = new McpOptions { Path = "/mcp" };
        var oauthOptions = new OAuthOptions
        {
            Server = new OAuthServerOptions { SupportedScopes = ["openid", "profile"] }
        };

        var issuerMetadata = McpExtensions.BuildProtectedResourceMetadata(
            request, mcpOptions, new JwtOptions { Mode = JwtMode.Issuer }, oauthOptions);
        issuerMetadata["resource"].ShouldBe("https://mcp.example.com/mcp");
        issuerMetadata["authorization_servers"].ShouldBe(new[] { "https://mcp.example.com" });

        var validatorMetadata = McpExtensions.BuildProtectedResourceMetadata(
            request,
            mcpOptions,
            new JwtOptions { Mode = JwtMode.Validator, Authority = "https://idp.example.com/" },
            oauthOptions);
        validatorMetadata["authorization_servers"].ShouldBe(new[] { "https://idp.example.com" });

        var challenge = McpExtensions.BuildWwwAuthenticateHeader(
            request, mcpOptions, "invalid_token", "Token expired");
        challenge.ShouldBe(
            "Bearer resource_metadata=\"https://mcp.example.com/.well-known/oauth-protected-resource/mcp\", error=\"invalid_token\", error_description=\"Token expired\"");
    }
//#endif

    [Fact]
    public void CreateOAuthAccessToken_WithResource_IncludesBothDefaultAudienceAndResourceAudience()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef")) { KeyId = "k1" };
        var signingKeyProvider = SubstituteFor<ISigningKeyProvider>();
        signingKeyProvider.SecurityKey.Returns(key);
        signingKeyProvider.Algorithm.Returns(SecurityAlgorithms.HmacSha256);

        var tokenService = new JwtTokenService(
            Options.Create(new JwtOptions { Issuer = "https://auth.example.com", Audience = "Void.Template.Client" }),
            SubstituteFor<IRepository<UserAccount>>(),
            SubstituteFor<IRepository<UserAccountRefreshToken>>(),
            TimeProvider.System,
            CreateLocalizer<ErrorMessages>(),
            signingKeyProvider);

        var jwtString = tokenService.CreateOAuthAccessToken(
            DefaultUserId.ToString(),
            "void_dcr_test",
            ["openid"],
            TimeSpan.FromMinutes(10),
            "alice",
            "https://mcp.example.com/mcp");

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(jwtString);
        jwt.Audiences.ShouldContain("Void.Template.Client");
        jwt.Audiences.ShouldContain("https://mcp.example.com/mcp");
    }

    [Fact]
    public async Task CleanupDynamicOAuthClientsJob_Execute_InvokesCleanupService()
    {
        var appService = SubstituteFor<IOAuthAppService>();
        appService.CleanupStaleDynamicClientsAsync(Arg.Any<CancellationToken>()).Returns(3);
        var logger = SubstituteFor<ILogger<CleanupDynamicOAuthClientsJob>>();

        var job = new CleanupDynamicOAuthClientsJob(appService, logger);
        await job.Execute();

        await appService.Received(1).CleanupStaleDynamicClientsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void BindOptions_OAuthServerArrays_DoNotDuplicateDefaultsWhenConfigured()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OAuth:Server:SupportedScopes:0"] = "openid",
                ["OAuth:Server:SupportedScopes:1"] = "profile",
                ["OAuth:Server:SupportedScopes:2"] = "email",
                ["OAuth:Server:SupportedScopes:3"] = "offline_access",
                ["OAuth:Server:DynamicClientRegistration:AllowedGrantTypes:0"] = "authorization_code",
                ["OAuth:Server:DynamicClientRegistration:AllowedGrantTypes:1"] = "refresh_token",
                ["OAuth:Server:DynamicClientRegistration:AllowedTokenEndpointAuthMethods:0"] = "none",
                ["OAuth:Server:DynamicClientRegistration:AllowedCustomRedirectSchemes:0"] = "cursor"
            })
            .Build();

        var bound = OptionsExtensions.BindOptions<OAuthOptions>(config);

        bound.Server.GetEffectiveSupportedScopes().ShouldBe(["openid", "profile", "email", "offline_access"]);
        bound.Server.DynamicClientRegistration.GetEffectiveAllowedGrantTypes().ShouldBe(["authorization_code", "refresh_token"]);
        bound.Server.DynamicClientRegistration.GetEffectiveAllowedTokenEndpointAuthMethods().ShouldBe(["none"]);
        bound.Server.DynamicClientRegistration.GetEffectiveAllowedCustomRedirectSchemes().ShouldBe(["cursor"]);
    }

    private JwksController CreateJwksController(bool dcrEnabled)
    {
        var signingKeyProvider = SubstituteFor<ISigningKeyProvider>();
        signingKeyProvider.ValidAlgorithms.Returns(["RS256"]);

        var controller = new JwksController(
            Options.Create(new JwtOptions { Issuer = "https://auth.example.com" }),
            Options.Create(new OAuthOptions
            {
                Server = new OAuthServerOptions
                {
                    DynamicClientRegistration = new OAuthDynamicClientRegistrationOptions { Enable = dcrEnabled }
                }
            }),
            signingKeyProvider)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateRequest("https", "auth.example.com").HttpContext
            }
        };

        return controller;
    }

    private static HttpRequest CreateRequest(string scheme, string host)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = scheme;
        context.Request.Host = new HostString(host);
        return context.Request;
    }
}
