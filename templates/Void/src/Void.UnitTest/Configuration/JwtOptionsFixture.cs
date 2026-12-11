using Shouldly;
using Void.Core.Options;

namespace Void.UnitTest.Configuration;

public sealed class JwtOptionsFixture : UnitTestBase
{
    [Fact]
    public void ModeFlags_ReflectConfiguredJwtMode()
    {
        var issuer = new JwtOptions { Mode = JwtMode.Issuer };
        issuer.IsIssuer.ShouldBeTrue();
        issuer.IsValidator.ShouldBeFalse();

        var validator = new JwtOptions { Mode = JwtMode.Validator };
        validator.IsIssuer.ShouldBeFalse();
        validator.IsValidator.ShouldBeTrue();
    }
}
