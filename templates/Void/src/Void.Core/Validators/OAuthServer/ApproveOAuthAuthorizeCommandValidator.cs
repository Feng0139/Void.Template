using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.OAuthServer;

namespace Void.Core.Validators.OAuthServer;

public sealed class ApproveOAuthAuthorizeCommandValidator : AbstractValidator<ApproveOAuthAuthorizeCommand>
{
    public ApproveOAuthAuthorizeCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.RequestId)
            .NotEmpty().WithLocalizedMessage(localizer, "OAuthRequestId.Required");
    }
}
