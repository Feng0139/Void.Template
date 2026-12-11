using Shouldly;
using Void.Core.Resources;
using Void.Core.Validators.Account;
using Void.Message.Commands.Account;

namespace Void.UnitTest.Validators.Account;

public sealed class LoginCommandValidatorFixture : UnitTestBase
{
    private readonly LoginCommandValidator _validator = new(CreateLocalizer<ValidationMessages>());

    [Fact]
    public async Task ValidCommand_PassesValidation()
    {
        var result = await _validator.ValidateAsync(
            new LoginCommand("alice", "Password123!"),
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyLogin_FailsValidation(string login)
    {
        var result = await _validator.ValidateAsync(
            new LoginCommand(login, "Password123!"),
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(error => error.PropertyName == nameof(LoginCommand.Login));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyPassword_FailsValidation(string password)
    {
        var result = await _validator.ValidateAsync(
            new LoginCommand("alice", password),
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(error => error.PropertyName == nameof(LoginCommand.Password));
    }
}
