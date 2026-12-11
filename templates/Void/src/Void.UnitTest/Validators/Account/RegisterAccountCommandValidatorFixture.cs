using Shouldly;
using Void.Core.Resources;
using Void.Core.Validators.Account;
using Void.Message.Commands.Account;

namespace Void.UnitTest.Validators.Account;

public sealed class RegisterAccountCommandValidatorFixture : UnitTestBase
{
    private readonly RegisterAccountCommandValidator _validator = new(CreateLocalizer<ValidationMessages>());

    [Fact]
    public async Task ValidCommand_PassesValidation()
    {
        var result = await _validator.ValidateAsync(
            new RegisterAccountCommand("alice", "Password123!", "alice@example.com"),
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BlankOrNullEmail_PassesValidation(string? email)
    {
        var result = await _validator.ValidateAsync(
            new RegisterAccountCommand("alice", "Password123!", email),
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task InvalidUserName_FailsValidation(string userName)
    {
        var result = await _validator.ValidateAsync(
            new RegisterAccountCommand(userName, "Password123!", "alice@example.com"),
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(error => error.PropertyName == nameof(RegisterAccountCommand.UserName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234567")]
    public async Task InvalidPassword_FailsValidation(string password)
    {
        var result = await _validator.ValidateAsync(
            new RegisterAccountCommand("alice", password, "alice@example.com"),
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(error => error.PropertyName == nameof(RegisterAccountCommand.Password));
    }

    [Fact]
    public async Task InvalidEmail_FailsValidation()
    {
        var result = await _validator.ValidateAsync(
            new RegisterAccountCommand("alice", "Password123!", "not-an-email"),
            TestContext.Current.CancellationToken);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(error => error.PropertyName == nameof(RegisterAccountCommand.Email));
    }
}
