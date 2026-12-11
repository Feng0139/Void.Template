using Shouldly;
using Void.Core.Options;

namespace Void.UnitTest.Caching;

public sealed class CacheOptionsFixture
{
    [Theory]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(":::", "")]
    [InlineData("void_identity", "void_identity:")]
    [InlineData("  void_identity:  ", "void_identity:")]
    [InlineData("void_identity::", "void_identity:")]
    public void GetNormalizedKeyPrefix_NormalizesWhitespaceAndTrailingColons(string rawPrefix, string expected)
    {
        var options = new CacheOptions { KeyPrefix = rawPrefix };

        options.GetNormalizedKeyPrefix().ShouldBe(expected);
    }

    [Theory]
    [InlineData("", "oauth:state:abc", "oauth:state:abc")]
    [InlineData("void_identity", "oauth:state:abc", "void_identity:oauth:state:abc")]
    [InlineData("void_identity:", ":oauth:state:abc", "void_identity:oauth:state:abc")]
    [InlineData("void_bot", "rbac:user_endpoints:", "void_bot:rbac:user_endpoints:")]
    public void FormatKey_PrependsPrefixWithoutDuplicateColons(string rawPrefix, string key, string expected)
    {
        var options = new CacheOptions { KeyPrefix = rawPrefix };

        options.FormatKey(key).ShouldBe(expected);
    }
}
