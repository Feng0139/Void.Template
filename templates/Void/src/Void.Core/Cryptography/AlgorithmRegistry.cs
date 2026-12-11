using System.Diagnostics.CodeAnalysis;

namespace Void.Core.Cryptography;

public interface ICryptoAlgorithm
{
    string AlgorithmId { get; }
}

public interface IAlgorithmRegistry<TAlgorithm> where TAlgorithm : class, ICryptoAlgorithm
{
    IReadOnlyCollection<TAlgorithm> All { get; }

    bool TryResolve(string? algorithmId, [NotNullWhen(true)] out TAlgorithm? algorithm);

    TAlgorithm Resolve(string algorithmId);
}

public interface IActiveAlgorithmRegistry<TAlgorithm> : IAlgorithmRegistry<TAlgorithm>
    where TAlgorithm : class, ICryptoAlgorithm
{
    TAlgorithm Active { get; }
}

public class AlgorithmRegistry<TAlgorithm> : IAlgorithmRegistry<TAlgorithm>
    where TAlgorithm : class, ICryptoAlgorithm
{
    private readonly Dictionary<string, TAlgorithm> _algorithms;

    public AlgorithmRegistry(IEnumerable<TAlgorithm> algorithms)
    {
        ArgumentNullException.ThrowIfNull(algorithms);

        _algorithms = new Dictionary<string, TAlgorithm>(StringComparer.OrdinalIgnoreCase);

        foreach (var algorithm in algorithms)
        {
            ArgumentNullException.ThrowIfNull(algorithm);

            if (string.IsNullOrWhiteSpace(algorithm.AlgorithmId))
                throw new InvalidOperationException(
                    $"Cryptography algorithm '{algorithm.GetType().Name}' must declare a non-empty AlgorithmId.");

            var id = algorithm.AlgorithmId.Trim();
            if (!_algorithms.TryAdd(id, algorithm))
                throw new InvalidOperationException(
                    $"Duplicate cryptography algorithm registration for '{id}'.");
        }

        if (_algorithms.Count == 0)
            throw new InvalidOperationException(
                $"At least one '{typeof(TAlgorithm).Name}' implementation must be registered.");
    }

    public IReadOnlyCollection<TAlgorithm> All => _algorithms.Values;

    public bool TryResolve(string? algorithmId, [NotNullWhen(true)] out TAlgorithm? algorithm)
    {
        if (string.IsNullOrWhiteSpace(algorithmId))
        {
            algorithm = null;
            return false;
        }

        return _algorithms.TryGetValue(algorithmId.Trim(), out algorithm);
    }

    public TAlgorithm Resolve(string algorithmId)
    {
        if (TryResolve(algorithmId, out var algorithm))
            return algorithm;

        var supported = string.Join(", ", _algorithms.Keys.OrderBy(key => key, StringComparer.OrdinalIgnoreCase));
        throw new InvalidOperationException(
            $"Unsupported {typeof(TAlgorithm).Name} '{algorithmId}'. Supported algorithms: [{supported}].");
    }
}

public sealed class ActiveAlgorithmRegistry<TAlgorithm> : AlgorithmRegistry<TAlgorithm>, IActiveAlgorithmRegistry<TAlgorithm>
    where TAlgorithm : class, ICryptoAlgorithm
{
    public ActiveAlgorithmRegistry(IEnumerable<TAlgorithm> algorithms, string activeAlgorithmId)
        : base(algorithms)
    {
        Active = Resolve(activeAlgorithmId);
    }

    public TAlgorithm Active { get; }
}
