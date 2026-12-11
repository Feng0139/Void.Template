using Riok.Mapperly.Abstractions;
using Void.Core.Persistence.Entities.Account;
using Void.Message.Dto.Account;

namespace Void.Core.Mappings;

[Mapper]
public static partial class AccountMapper
{
    [MapperIgnoreSource(nameof(UserAccount.PasswordHash))]
    [MapperIgnoreSource(nameof(UserAccount.Status))]
    [MapperIgnoreSource(nameof(UserAccount.EmailVerifiedAt))]
    [MapperIgnoreSource(nameof(UserAccount.CreatedBy))]
    [MapperIgnoreSource(nameof(UserAccount.UpdatedAt))]
    [MapperIgnoreSource(nameof(UserAccount.LastModifiedBy))]
    public static partial UserAccountDto ToDto(UserAccount entity);
}
