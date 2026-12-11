using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Requests.OAuthServer;

namespace Void.Core.Validators.OAuthServer;

public sealed class GetOAuthAuthorizeContextQueryValidator : AbstractValidator<GetOAuthAuthorizeContextQuery>
{
    public GetOAuthAuthorizeContextQueryValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(query => query.RequestId)
            .NotEmpty().WithLocalizedMessage(localizer, "OAuthRequestId.Required");
    }
}
