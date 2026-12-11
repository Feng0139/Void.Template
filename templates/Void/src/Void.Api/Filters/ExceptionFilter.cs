using System.Diagnostics;
using System.Net;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Localization;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Resources;
//#if (EnableOAuthServer)
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuthServer;
//#endif
using Void.Message.Responses;

namespace Void.Api.Filters;

public sealed class ExceptionFilter : IExceptionFilter
{
    private readonly ILogger<ExceptionFilter> _logger;
    private readonly IStringLocalizer<ErrorMessages> _localizer;

    public ExceptionFilter(ILogger<ExceptionFilter> logger, IStringLocalizer<ErrorMessages> localizer)
    {
        _logger = logger;
        _localizer = localizer;
    }

    public void OnException(ExceptionContext context)
    {
        var traceId = Activity.Current?.TraceId.ToString();

        switch (context.Exception)
        {
//#if (EnableOAuthServer)
            case OAuthServerException oauthException:
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                context.HttpContext.Response.Headers.Pragma = "no-cache";
                if (oauthException.StatusCode == HttpStatusCode.Unauthorized
                    && oauthException.Error == OAuthServerConstants.Errors.InvalidClient)
                {
                    context.HttpContext.Response.Headers.WWWAuthenticate = "Basic realm=\"oauth\"";
                }
                else if (oauthException.Error is OAuthServerConstants.Errors.InvalidToken
                         or OAuthServerConstants.Errors.InsufficientScope)
                {
                    var escapedDescription = oauthException.Message.Replace("\"", "\\\"");
                    context.HttpContext.Response.Headers.WWWAuthenticate =
                        $"Bearer error=\"{oauthException.Error}\", error_description=\"{escapedDescription}\"";
                }

                context.Result = new ObjectResult(new OAuthErrorResponse(oauthException.Error, oauthException.Message))
                {
                    StatusCode = (int)oauthException.StatusCode
                };
                break;
//#endif

            case ValidationException validationException:
                context.Result = new ObjectResult(new VoidResponse
                {
                    Success = false,
                    Message = _localizer.GetError("VALIDATION_FAILED"),
                    ErrorCode = "VALIDATION_ERROR",
                    TraceId = traceId,
                    Errors = validationException.Errors
                        .GroupBy(failure => failure.PropertyName)
                        .ToDictionary(
                            group => group.Key,
                            group => group.Select(failure => failure.ErrorMessage).ToArray())
                })
                {
                    StatusCode = StatusCodes.Status400BadRequest
                };
                break;

            case BusinessException businessException:
                context.Result = new ObjectResult(new VoidResponse
                {
                    Success = false,
                    Message = businessException.Message,
                    ErrorCode = businessException.ErrorCode,
                    TraceId = traceId
                })
                {
                    StatusCode = (int)businessException.Code
                };
                break;

            default:
                _logger.LogError(context.Exception, "Unhandled exception");
                var response = VoidResponse.Fail(
                    _localizer.GetError("INTERNAL_SERVER_ERROR"),
                    "INTERNAL_ERROR");
                response.TraceId = traceId;
                context.Result = new ObjectResult(response)
                {
                    StatusCode = (int)HttpStatusCode.InternalServerError
                };
                break;
        }

        context.ExceptionHandled = true;
    }
}
