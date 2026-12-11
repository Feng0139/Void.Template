using System.Linq.Expressions;
using NSubstitute;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.ApiKey;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Constants.Security;

namespace Void.UnitTest.Services.Security;

public sealed class SystemApiKeyRoleServiceFixture : UnitTestBase
{
    private readonly IRepository<SystemApiKey> _systemApiKeyRepository = SubstituteFor<IRepository<SystemApiKey>>();
    private readonly IRepository<Role> _roleRepository = SubstituteFor<IRepository<Role>>();
    private readonly IRepository<SystemApiKeyRole> _systemApiKeyRoleRepository = SubstituteFor<IRepository<SystemApiKeyRole>>();
    private readonly IRoleService _roleService = SubstituteFor<IRoleService>();
    private readonly SystemApiKeyRoleService _service;

    public SystemApiKeyRoleServiceFixture()
    {
        _service = new SystemApiKeyRoleService(
            _systemApiKeyRepository,
            _roleRepository,
            _systemApiKeyRoleRepository,
            _roleService,
            TimeProvider.System,
            CreateLocalizer<ErrorMessages>());
    }

    [Fact]
    public async Task AssignRolesToSystemApiKeyAsync_WhenKeyNotFound_ThrowsNotFoundException()
    {
        _systemApiKeyRepository
            .AnyAsync(Arg.Any<Expression<Func<SystemApiKey, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var exception = await Should.ThrowAsync<NotFoundException>(() =>
            _service.AssignRolesToSystemApiKeyAsync(
                new AssignRolesToSystemApiKeyCommand(Guid.NewGuid(), [Guid.NewGuid()]),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("SYSTEM_API_KEY_NOT_FOUND");
    }

    [Fact]
    public async Task AssignRolesToSystemApiKeyAsync_WhenSuperAdminIncluded_ThrowsForbiddenException()
    {
        _systemApiKeyRepository
            .AnyAsync(Arg.Any<Expression<Func<SystemApiKey, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var exception = await Should.ThrowAsync<ForbiddenException>(() =>
            _service.AssignRolesToSystemApiKeyAsync(
                new AssignRolesToSystemApiKeyCommand(Guid.NewGuid(), [RoleConstants.SuperAdminId]),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("RBAC_SYSTEM_API_KEY_SUPERADMIN_FORBIDDEN");
    }

    [Fact]
    public async Task ReplaceSystemApiKeyRolesAsync_WhenKeyNotFound_ThrowsNotFoundException()
    {
        _systemApiKeyRepository
            .AnyAsync(Arg.Any<Expression<Func<SystemApiKey, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var exception = await Should.ThrowAsync<NotFoundException>(() =>
            _service.ReplaceSystemApiKeyRolesAsync(
                new ReplaceSystemApiKeyRolesCommand(Guid.NewGuid(), [Guid.NewGuid()]),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("SYSTEM_API_KEY_NOT_FOUND");
    }

    [Fact]
    public async Task ReplaceSystemApiKeyRolesAsync_WhenSuperAdminIncluded_ThrowsForbiddenException()
    {
        _systemApiKeyRepository
            .AnyAsync(Arg.Any<Expression<Func<SystemApiKey, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var exception = await Should.ThrowAsync<ForbiddenException>(() =>
            _service.ReplaceSystemApiKeyRolesAsync(
                new ReplaceSystemApiKeyRolesCommand(Guid.NewGuid(), [RoleConstants.SuperAdminId]),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("RBAC_SYSTEM_API_KEY_SUPERADMIN_FORBIDDEN");
    }
}
