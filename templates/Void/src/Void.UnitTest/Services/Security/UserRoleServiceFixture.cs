using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using NSubstitute;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Identity;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Constants.Security;
using Void.Message.Enum.Account;
using Void.Message.Enum.Security;

namespace Void.UnitTest.Services.Security;

public sealed class UserRoleServiceFixture : UnitTestBase
{
    private readonly Guid _bootstrapAdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly IRepository<UserAccount> _accountRepository = SubstituteFor<IRepository<UserAccount>>();
    private readonly IRepository<Role> _roleRepository = SubstituteFor<IRepository<Role>>();
    private readonly IRepository<UserRole> _userRoleRepository = SubstituteFor<IRepository<UserRole>>();
    private readonly IRepository<SecurityBootstrapClaim> _bootstrapClaimRepository = SubstituteFor<IRepository<SecurityBootstrapClaim>>();
    private readonly IRoleService _roleService = SubstituteFor<IRoleService>();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 24, 15, 0, 0, TimeSpan.Zero));

    private readonly List<UserAccount> _accounts = [];
    private readonly List<Role> _roles = [];
    private readonly List<UserRole> _userRoles = [];
    private readonly List<SecurityBootstrapClaim> _bootstrapClaims = [];

    public UserRoleServiceFixture()
    {
        _roles.Add(new Role
        {
            Id = RoleConstants.SuperAdminId,
            Code = RoleConstants.SuperAdminCode,
            Name = "SuperAdmin",
            Status = SecurityStatus.Enabled,
            IsBuiltIn = true
        });

        _accounts.Add(new UserAccount
        {
            Id = _bootstrapAdminId,
            UserName = "bootstrap_admin",
            Status = AccountStatus.Active
        });

        _userRoles.Add(new UserRole
        {
            Id = Guid.NewGuid(),
            AccountId = _bootstrapAdminId,
            RoleId = RoleConstants.SuperAdminId,
            Deadline = null
        });

        _bootstrapClaims.Add(new SecurityBootstrapClaim
        {
            Id = RoleConstants.SuperAdminBootstrapClaim,
            AccountId = _bootstrapAdminId,
            CreatedAt = _timeProvider.GetUtcNow()
        });

        _accountRepository.AnyAsync(Arg.Any<Expression<Func<UserAccount, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(_accounts.Any(call.Arg<Expression<Func<UserAccount, bool>>>().Compile())));
        _roleRepository.AnyAsync(Arg.Any<Expression<Func<Role, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(_roles.Any(call.Arg<Expression<Func<Role, bool>>>().Compile())));
        _userRoleRepository.AnyAsync(Arg.Any<Expression<Func<UserRole, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(_userRoles.Any(call.Arg<Expression<Func<UserRole, bool>>>().Compile())));

        _userRoleRepository.Query().Returns(_ => new TestAsyncEnumerable<UserRole>(_userRoles));
        _userRoleRepository.QueryNoTracking().Returns(_ => new TestAsyncEnumerable<UserRole>(_userRoles));
        _bootstrapClaimRepository.QueryNoTracking().Returns(_ => new TestAsyncEnumerable<SecurityBootstrapClaim>(_bootstrapClaims));
    }

    [Fact]
    public async Task BootstrapSuperAdmin_CannotRemoveOrExpireOwnSuperAdminRoleEvenWhenAnotherExists()
    {
        var secondAdminId = AddSuperAdmin("second_admin", AccountStatus.Active, deadline: null);
        var service = CreateService(_bootstrapAdminId);

        var unassignEx = await Should.ThrowAsync<ForbiddenException>(() =>
            service.UnassignRolesFromUserAsync(
                new UnassignRolesFromUserCommand(_bootstrapAdminId, [RoleConstants.SuperAdminId]),
                TestContext.Current.CancellationToken));
        unassignEx.ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");

        var deadlineEx = await Should.ThrowAsync<ForbiddenException>(() =>
            service.UpdateUserRoleDeadlineAsync(
                new UpdateUserRoleDeadlineCommand(_bootstrapAdminId, RoleConstants.SuperAdminId, _timeProvider.GetUtcNow().AddDays(30)),
                TestContext.Current.CancellationToken));
        deadlineEx.ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");

        // Second (non-bootstrap) SuperAdmin can be given a deadline because bootstrap remains permanent & active.
        var targetDeadline = _timeProvider.GetUtcNow().AddDays(7);
        await service.UpdateUserRoleDeadlineAsync(
            new UpdateUserRoleDeadlineCommand(secondAdminId, RoleConstants.SuperAdminId, targetDeadline),
            TestContext.Current.CancellationToken);
        _userRoles.Single(item => item.AccountId == secondAdminId).Deadline.ShouldBe(targetDeadline);
    }

    [Fact]
    public async Task SolePermanentActiveNonBootstrapSuperAdmin_CannotBeGivenFutureDeadlineOrUnassigned()
    {
        // Disable bootstrap account so alice is the sole permanent active SuperAdmin.
        _accounts.Single(item => item.Id == _bootstrapAdminId).Status = AccountStatus.Disabled;
        var aliceId = AddSuperAdmin("alice", AccountStatus.Active, deadline: null);
        AddSuperAdmin("temp_admin", AccountStatus.Active, deadline: _timeProvider.GetUtcNow().AddDays(1));

        var service = CreateService(aliceId);

        var futureDeadlineEx = await Should.ThrowAsync<ConflictException>(() =>
            service.UpdateUserRoleDeadlineAsync(
                new UpdateUserRoleDeadlineCommand(aliceId, RoleConstants.SuperAdminId, _timeProvider.GetUtcNow().AddDays(30)),
                TestContext.Current.CancellationToken));
        futureDeadlineEx.ErrorCode.ShouldBe("RBAC_LAST_SUPERADMIN_REQUIRED");

        var unassignEx = await Should.ThrowAsync<ConflictException>(() =>
            service.UnassignRolesFromUserAsync(
                new UnassignRolesFromUserCommand(aliceId, [RoleConstants.SuperAdminId]),
                TestContext.Current.CancellationToken));
        unassignEx.ErrorCode.ShouldBe("RBAC_LAST_SUPERADMIN_REQUIRED");
    }

    [Fact]
    public async Task NonBootstrapSuperAdmin_WhenAnotherPermanentActiveSuperAdminExists_CanBeGivenDeadline()
    {
        var aliceId = AddSuperAdmin("alice", AccountStatus.Active, deadline: null);
        var service = CreateService(aliceId);

        var targetDeadline = _timeProvider.GetUtcNow().AddDays(7);
        await service.UpdateUserRoleDeadlineAsync(
            new UpdateUserRoleDeadlineCommand(aliceId, RoleConstants.SuperAdminId, targetDeadline),
            TestContext.Current.CancellationToken);

        _userRoles.Single(item => item.AccountId == aliceId).Deadline.ShouldBe(targetDeadline);
    }

    private Guid AddSuperAdmin(string userName, AccountStatus status, DateTimeOffset? deadline)
    {
        var id = Guid.NewGuid();
        _accounts.Add(new UserAccount { Id = id, UserName = userName, Status = status });
        _userRoles.Add(new UserRole
        {
            Id = Guid.NewGuid(),
            AccountId = id,
            RoleId = RoleConstants.SuperAdminId,
            Deadline = deadline
        });
        return id;
    }

    private UserRoleService CreateService(Guid currentAccountId)
    {
        return new UserRoleService(
            _accountRepository,
            _roleRepository,
            _userRoleRepository,
            _bootstrapClaimRepository,
            _roleService,
            CreateCurrentUser(id: currentAccountId),
            _timeProvider,
            CreateLocalizer<ErrorMessages>());
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable)
        {
        }

        public TestAsyncEnumerable(Expression expression) : base(expression)
        {
        }

        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            return new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        }
    }

    private sealed class TestAsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => new TestAsyncEnumerable<TEntity>(expression);

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new TestAsyncEnumerable<TElement>(expression);

        public object? Execute(Expression expression) => inner.Execute(expression);

        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var expectedResultType = typeof(TResult).GetGenericArguments()[0];
            var executeMethod = typeof(IQueryProvider)
                .GetMethods()
                .Single(method => method.Name == nameof(IQueryProvider.Execute)
                                  && method.IsGenericMethod
                                  && method.GetParameters().Length == 1)
                .MakeGenericMethod(expectedResultType);

            var executionResult = executeMethod.Invoke(inner, [expression]);
            return (TResult)typeof(Task)
                .GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(expectedResultType)
                .Invoke(null, [executionResult])!;
        }
    }

    private sealed class TestAsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;

        public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(inner.MoveNext());

        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
