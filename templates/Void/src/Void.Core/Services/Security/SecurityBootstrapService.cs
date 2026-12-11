using Void.Core.DependencyInjection;
using Void.Core.Persistence.Db;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Message.Constants.Security;
using Void.Message.Enum.Security;

namespace Void.Core.Services.Security;

public interface ISecurityBootstrapService
{
    Task TryClaimBootstrapSuperAdminAsync(Guid accountId, CancellationToken cancellationToken = default);
}

public sealed class SecurityBootstrapService(
    IDbSqlExecutor dbSqlExecutor,
    IRepository<UserRole> userRoleRepository,
    TimeProvider timeProvider)
    : ISecurityBootstrapService, IScopedDependency
{
    public async Task TryClaimBootstrapSuperAdminAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var claimKey = RoleConstants.SuperAdminBootstrapClaim;

        var claimed = await dbSqlExecutor.ExecuteSqlAsync(
            $"""
             INSERT INTO "SecurityBootstrapClaim" ("Id", "AccountId", "CreatedAt")
             VALUES ({claimKey}, {accountId}, {now})
             ON CONFLICT ("Id") DO NOTHING
             """,
            cancellationToken);

        if (claimed != 1)
            return;

        // Ensure the built-in SuperAdmin role exists (also guards against reset test databases).
        var superAdminId = RoleConstants.SuperAdminId;
        var superAdminCode = RoleConstants.SuperAdminCode;
        var enabledStatus = (int)SecurityStatus.Enabled;
        await dbSqlExecutor.ExecuteSqlAsync(
            $"""
             INSERT INTO "Role" ("Id", "ParentId", "Code", "Name", "Description", "Sequence", "Status", "IsBuiltIn", "CreatedAt")
             VALUES ({superAdminId}, {Guid.Empty}, {superAdminCode}, {superAdminCode}, 'Built-in system super administrator with unrestricted access', 0, {enabledStatus}, TRUE, {now})
             ON CONFLICT ("Id") DO NOTHING
             """,
            cancellationToken);

        await userRoleRepository.InsertAsync(
            new UserRole
            {
                Id = Guid.NewGuid(),
                AccountId = accountId,
                RoleId = superAdminId,
                Deadline = null
            },
            cancellationToken);
    }
}
