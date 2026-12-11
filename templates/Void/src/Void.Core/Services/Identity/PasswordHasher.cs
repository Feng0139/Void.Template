using Void.Core.Cryptography;
using Void.Core.Cryptography.PasswordHashing;
using Void.Core.DependencyInjection;

namespace Void.Core.Services.Identity;

public interface IPasswordHasher
{
    string DummyHash { get; }

    string Hash(string password);

    bool Verify(string password, string passwordHash);

    bool NeedsRehash(string passwordHash);
}

public sealed class PasswordHasher : IPasswordHasher, ISingletonDependency
{
    private readonly IActiveAlgorithmRegistry<IPasswordHashAlgorithm> _registry;

    public PasswordHasher(IActiveAlgorithmRegistry<IPasswordHashAlgorithm> registry)
    {
        _registry = registry;
        DummyHash = _registry.Active.Hash("Void.Template.Dummy.Password!");
    }

    public string DummyHash { get; }

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        return _registry.Active.Hash(password);
    }

    public bool Verify(string password, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(passwordHash))
            return false;

        var algorithm = ResolveForHash(passwordHash);
        return algorithm is not null && algorithm.Verify(password, passwordHash);
    }

    public bool NeedsRehash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            return false;

        var algorithm = ResolveForHash(passwordHash);
        if (algorithm is null)
            return false;

        return !string.Equals(algorithm.AlgorithmId, _registry.Active.AlgorithmId, StringComparison.OrdinalIgnoreCase)
               || algorithm.NeedsRehash(passwordHash);
    }

    private IPasswordHashAlgorithm? ResolveForHash(string passwordHash)
    {
        foreach (var algorithm in _registry.All)
        {
            if (algorithm.CanHandle(passwordHash))
                return algorithm;
        }

        return null;
    }
}
