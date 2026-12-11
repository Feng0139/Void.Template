namespace Void.Core.Cryptography.PasswordHashing;

public interface IPasswordHashAlgorithm : ICryptoAlgorithm
{
    string FormatPrefix { get; }

    bool CanHandle(string passwordHash);

    string Hash(string password);

    bool Verify(string password, string passwordHash);

    bool NeedsRehash(string passwordHash);
}
