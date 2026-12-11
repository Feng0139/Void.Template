using DryIoc;
using FluentValidation;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.OAuthServer;
using Void.Core.Persistence.Repositories;
using Void.Core.Services.Identity;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Enum.OAuthServer;
using Void.Message.Requests.OAuthServer;

namespace Void.IntegrationTest.Services.OAuth;

public sealed class OAuthAppManagementFixture(IntegrationTestFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly Guid UserAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid UserBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task CreateAndManageOwnClients_EnforcesOwnerIsolation()
    {
        var created = await SendAsync(
            new CreateOAuthClientCommand(
                "User A App",
                "Owned by A",
                OAuthClientType.Confidential,
                ["https://a.example.com/callback"],
                [OAuthServerConstants.GrantTypes.AuthorizationCode, OAuthServerConstants.GrantTypes.RefreshToken],
                ["openid", "profile"]),
            AsUser(UserAId, "user_a"));

        created.Success.ShouldBeTrue();
        created.Data.ShouldNotBeNull();
        created.Data.Client.ClientId.ShouldStartWith("void_");
        created.Data.Client.CreatedBy.ShouldBe(UserAId);
        created.Data.ClientSecret.ShouldNotBeNullOrWhiteSpace();

        var clientId = created.Data.Client.Id;

        var myClientsA = await SendAsync(new GetMyOAuthClientsQuery(), AsUser(UserAId, "user_a"));
        myClientsA.Data.ShouldNotBeNull();
        myClientsA.Data.Count.ShouldBe(1);
        myClientsA.Data[0].Id.ShouldBe(clientId);

        var myClientsB = await SendAsync(new GetMyOAuthClientsQuery(), AsUser(UserBId, "user_b"));
        myClientsB.Data.ShouldNotBeNull();
        myClientsB.Data.ShouldBeEmpty();

        var getByB = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(new GetMyOAuthClientByIdQuery(clientId), AsUser(UserBId, "user_b")));
        getByB.ErrorCode.ShouldBe("OAUTH_CLIENT_FORBIDDEN");

        var updateByB = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(
                new UpdateOAuthClientCommand(
                    clientId,
                    "Hijacked",
                    null,
                    ["https://b.example.com/cb"],
                    [OAuthServerConstants.GrantTypes.AuthorizationCode],
                    ["openid"],
                    true,
                    true,
                    true),
                AsUser(UserBId, "user_b")));
        updateByB.ErrorCode.ShouldBe("OAUTH_CLIENT_FORBIDDEN");

        var rotateByB = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(new RotateOAuthClientSecretCommand(clientId), AsUser(UserBId, "user_b")));
        rotateByB.ErrorCode.ShouldBe("OAUTH_CLIENT_FORBIDDEN");

        var deleteByB = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(new DeleteOAuthClientCommand(clientId), AsUser(UserBId, "user_b")));
        deleteByB.ErrorCode.ShouldBe("OAUTH_CLIENT_FORBIDDEN");
    }

    [Fact]
    public async Task UpdateAndRotateSecret_PersistsChangesAndInvalidatesPreviousSecret()
    {
        var created = await SendAsync(
            new CreateOAuthClientCommand(
                "Original App",
                null,
                OAuthClientType.Confidential,
                ["https://app.example.com/cb1"],
                [OAuthServerConstants.GrantTypes.AuthorizationCode],
                ["openid"]),
            AsUser(UserAId, "user_a"));

        var oldSecret = created.Data!.ClientSecret!;
        var id = created.Data.Client.Id;

        var updated = await SendAsync(
            new UpdateOAuthClientCommand(
                id,
                "Updated App",
                "New description",
                ["https://app.example.com/cb2"],
                [OAuthServerConstants.GrantTypes.AuthorizationCode, OAuthServerConstants.GrantTypes.ClientCredentials],
                ["openid", "api:read"],
                true,
                false,
                true),
            AsUser(UserAId, "user_a"));

        updated.Data.ShouldNotBeNull();
        updated.Data.Name.ShouldBe("Updated App");
        updated.Data.RequireConsent.ShouldBeFalse();
        updated.Data.RedirectUris.ShouldBe(["https://app.example.com/cb2"]);

        var rotated = await SendAsync(new RotateOAuthClientSecretCommand(id), AsUser(UserAId, "user_a"));
        rotated.Data.ShouldNotBeNull();
        rotated.Data.ClientSecret.ShouldNotBe(oldSecret);

        await Run<IRepository<OAuthClient>, IOAuthAppService>(async (repository, appService) =>
        {
            var entity = await repository.SingleOrDefaultAsync(x => x.Id == id, TestCancellationToken);
            entity.ShouldNotBeNull();
            appService.VerifySecret(entity, oldSecret).ShouldBeFalse();
            appService.VerifySecret(entity, rotated.Data.ClientSecret).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task CreateClient_WithInvalidRedirectUriOrGrantType_ThrowsValidationException()
    {
        await Should.ThrowAsync<ValidationException>(() =>
            SendAsync(new CreateOAuthClientCommand(
                "Bad App",
                null,
                OAuthClientType.Public,
                ["https://app.example.com/cb#fragment"],
                ["implicit"],
                ["openid"])));
    }

    private static Action<IContainer> AsUser(Guid userId, string userName)
    {
        return container => container.RegisterInstance<ICurrentUser>(
            new IntegrationTestUser { Id = userId, UserName = userName, IsAuthenticated = true },
            IfAlreadyRegistered.Replace);
    }
}
