using Shouldly;
using Void.Core.Cryptography;

namespace Void.UnitTest.Cryptography;

public sealed class AlgorithmRegistryFixture : UnitTestBase
{
    private sealed record FakeAlgorithm(string AlgorithmId) : ICryptoAlgorithm;

    [Fact]
    public void Resolve_IsCaseInsensitive_AndReturnsMatchingAlgorithm()
    {
        var first = new FakeAlgorithm("alg-v1");
        var second = new FakeAlgorithm("alg-v2");
        var registry = new AlgorithmRegistry<FakeAlgorithm>([first, second]);

        registry.All.Count.ShouldBe(2);
        registry.Resolve("ALG-V1").ShouldBeSameAs(first);
        registry.TryResolve("alg-v2", out var resolved).ShouldBeTrue();
        resolved.ShouldBeSameAs(second);
        registry.TryResolve("unknown", out var missing).ShouldBeFalse();
        missing.ShouldBeNull();
    }

    [Fact]
    public void Resolve_WhenUnknown_ThrowsInvalidOperationException()
    {
        var registry = new AlgorithmRegistry<FakeAlgorithm>([new FakeAlgorithm("alg-v1")]);

        Should.Throw<InvalidOperationException>(() => registry.Resolve("missing"));
    }

    [Fact]
    public void Constructor_WhenDuplicateOrEmpty_ThrowsInvalidOperationException()
    {
        Should.Throw<InvalidOperationException>(() => new AlgorithmRegistry<FakeAlgorithm>([]));
        Should.Throw<InvalidOperationException>(() =>
            new AlgorithmRegistry<FakeAlgorithm>([new FakeAlgorithm("dup"), new FakeAlgorithm("DUP")]));
    }

    [Fact]
    public void ActiveRegistry_BindsConfiguredActiveAlgorithm()
    {
        var first = new FakeAlgorithm("v1");
        var second = new FakeAlgorithm("v2");

        var registry = new ActiveAlgorithmRegistry<FakeAlgorithm>([first, second], "V2");
        registry.Active.ShouldBeSameAs(second);

        Should.Throw<InvalidOperationException>(() =>
            new ActiveAlgorithmRegistry<FakeAlgorithm>([first, second], "v3"));
    }
}
