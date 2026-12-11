using Microsoft.Extensions.Localization;
using Void.Core.Resources;

namespace Void.Core.Extensions;

public static class LocalizedErrorExtensions
{
    /// <summary>
    /// Resolves a localized error message from the error resources by error code
    /// (the resource key equals the error code).
    /// </summary>
    public static string GetError(this IStringLocalizer<ErrorMessages> localizer, string errorCode, params object[] args)
    {
        return localizer[errorCode, args];
    }
}
