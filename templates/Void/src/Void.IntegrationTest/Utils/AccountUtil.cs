using Microsoft.EntityFrameworkCore;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Enum.Account;

namespace Void.IntegrationTest.Utils;

public static class AccountUtil
{
    public static async Task<UserAccountDto> RegisterAccountAsync(
        this IntegrationTestBase test,
        string? userName = null,
        string password = "Password123!",
        string? email = null)
    {
        var resolvedUserName = userName ?? $"user_{Guid.NewGuid():N}"[..16];
        var response = await test.SendAsync(new RegisterAccountCommand(resolvedUserName, password, email));

        return response.Data!;
    }

    public static Task UpdateAccountStatusAsync(
        this IntegrationTestBase test,
        Guid accountId,
        AccountStatus status)
    {
        return test.RunWithUnitOfWork<IRepository<UserAccount>>(async repository =>
        {
            var account = await repository
                .Query()
                .SingleAsync(x => x.Id == accountId, IntegrationTestBase.TestCancellationToken);
            account.Status = status;
        });
    }
}
