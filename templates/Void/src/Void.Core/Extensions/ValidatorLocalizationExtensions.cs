using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Resources;

namespace Void.Core.Extensions;

/// <summary>
/// FluentValidation helper that resolves failure messages from the validation
/// localization resources instead of hard-coded strings.
/// </summary>
public static class ValidatorLocalizationExtensions
{
    /// <summary>Adds a localized failure message resolved from the given resource key.</summary>
    public static IRuleBuilderOptions<T, TProperty> WithLocalizedMessage<T, TProperty>(
        this IRuleBuilderOptions<T, TProperty> rule,
        IStringLocalizer<ValidationMessages> localizer,
        string messageKey)
    {
        return rule.WithMessage(_ => localizer[messageKey]);
    }
}
