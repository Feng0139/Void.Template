using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Localization;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using Void.Api.Mcp.Errors;
using Void.Core.Resources;
using Void.Message.Responses;

namespace Void.Api.Mcp;

/// <summary>
/// Builds uniform MCP <see cref="CallToolResult"/> payloads from Mediator <see cref="VoidResponse"/>
/// results and domain/validation exceptions, delegating exception mapping and <c>nextStep</c>
/// resolution to pluggable <see cref="IMcpExceptionMapper"/> and <see cref="IMcpNextStepResolver"/> services.
/// </summary>
public static class McpToolResult
{
    public const int DefaultMaxResultChars = 32_768;

    private static readonly JsonSerializerOptions DefaultJsonOptions = CreateDefaultJsonOptions();

    public static JsonSerializerOptions CreateDefaultJsonOptions()
    {
        var options = new JsonSerializerOptions(McpJsonUtilities.DefaultOptions)
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            TypeInfoResolver = McpJsonUtilities.DefaultOptions.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver()
        };

        if (!options.Converters.OfType<JsonStringEnumConverter>().Any())
            options.Converters.Add(new JsonStringEnumConverter());

        return options;
    }

    public static CallToolResult Ok(object? data, JsonSerializerOptions? jsonOptions = null)
    {
        var options = jsonOptions ?? DefaultJsonOptions;
        string text;
        JsonNode? dataNode;

        switch (data)
        {
            case null:
                text = "{}";
                dataNode = null;
                break;
            case string s:
                text = s;
                dataNode = JsonValue.Create(s);
                break;
            default:
                text = JsonSerializer.Serialize(data, options);
                dataNode = JsonNode.Parse(text);
                break;
        }

        var structured = new JsonObject
        {
            ["data"] = dataNode,
            ["truncated"] = false
        };

        return new CallToolResult
        {
            IsError = false,
            Content = [new TextContentBlock { Text = text }],
            StructuredContent = JsonSerializer.SerializeToElement(structured, options)
        };
    }

    public static CallToolResult ApplyTruncation(
        CallToolResult result,
        int maxResultChars,
        JsonSerializerOptions? jsonOptions = null)
    {
        if (result.IsError == true || maxResultChars <= 0 || result.Content.Count != 1)
            return result;

        if (result.Content[0] is not TextContentBlock { Text: { Length: > 0 } text } || text.Length <= maxResultChars)
            return result;

        var options = jsonOptions ?? DefaultJsonOptions;
        var cut = CutAt(text, maxResultChars);
        var nextStep = $"The result has {text.Length} characters and only the first {cut} are shown; narrow the call with filters or pagination to read the rest.";
        var structured = new JsonObject
        {
            ["truncated"] = true,
            ["totalChars"] = text.Length,
            ["nextStep"] = nextStep
        };

        return new CallToolResult
        {
            IsError = false,
            Content =
            [
                new TextContentBlock { Text = text[..cut] },
                new TextContentBlock { Text = $"Next step: {nextStep}" }
            ],
            StructuredContent = JsonSerializer.SerializeToElement(structured, options)
        };
    }

    /// <summary>
    /// Cuts <paramref name="text"/> at most at <paramref name="maxResultChars"/> without splitting a UTF-16 surrogate pair.
    /// </summary>
    public static int CutAt(string text, int maxResultChars)
    {
        if (maxResultChars >= text.Length)
            return text.Length;

        return char.IsHighSurrogate(text[maxResultChars - 1]) ? maxResultChars - 1 : maxResultChars;
    }

    public static CallToolResult Error(
        string errorCode,
        string message,
        object? errors = null,
        string? nextStep = null,
        Exception? exception = null,
        IMcpNextStepResolver? nextSteps = null,
        string? toolName = null,
        JsonSerializerOptions? jsonOptions = null)
    {
        var options = jsonOptions ?? DefaultJsonOptions;
        var context = new McpErrorContext(errorCode, exception, toolName);
        var resolvedNextStep = string.IsNullOrWhiteSpace(nextStep)
            ? nextSteps?.Resolve(context) ?? DefaultMcpNextStepProvider.ResolveDefault(context)
            : nextStep;

        var structured = JsonSerializer.SerializeToElement(
            new { errorCode, message, errors, nextStep = resolvedNextStep },
            options);

        var detail = errors is null
            ? string.Empty
            : $"\nDetails: {JsonSerializer.Serialize(errors, options)}";

        return new CallToolResult
        {
            IsError = true,
            Content = [new TextContentBlock { Text = $"[{errorCode}] {message}{detail}\nNext step: {resolvedNextStep}" }],
            StructuredContent = structured
        };
    }

    public static CallToolResult FromResponse(
        VoidResponse response,
        IMcpNextStepResolver? nextSteps = null,
        string? toolName = null,
        JsonSerializerOptions? jsonOptions = null)
    {
        if (response.Success)
            return Ok(new { success = true, message = response.Message }, jsonOptions);

        return Error(
            response.ErrorCode ?? "BUSINESS_ERROR",
            response.Message ?? "Operation failed.",
            response.Errors,
            nextSteps: nextSteps,
            toolName: toolName,
            jsonOptions: jsonOptions);
    }

    public static CallToolResult FromResponse<T>(
        VoidResponse<T> response,
        IMcpNextStepResolver? nextSteps = null,
        string? toolName = null,
        JsonSerializerOptions? jsonOptions = null)
    {
        if (response.Success)
            return Ok(response.Data, jsonOptions);

        return Error(
            response.ErrorCode ?? "BUSINESS_ERROR",
            response.Message ?? "Operation failed.",
            response.Errors,
            nextSteps: nextSteps,
            toolName: toolName,
            jsonOptions: jsonOptions);
    }

    public static async Task<CallToolResult> ExecuteAsync(
        Func<Task<VoidResponse>> action,
        IStringLocalizer<ErrorMessages>? localizer = null,
        ILogger? logger = null,
        string? toolName = null,
        IEnumerable<IMcpExceptionMapper>? exceptionMappers = null,
        IMcpNextStepResolver? nextSteps = null,
        JsonSerializerOptions? jsonOptions = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return FromResponse(await action(), nextSteps, toolName, jsonOptions);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return FromException(ex, localizer, logger, toolName, exceptionMappers, nextSteps, jsonOptions);
        }
    }

    public static async Task<CallToolResult> ExecuteAsync<T>(
        Func<Task<VoidResponse<T>>> action,
        IStringLocalizer<ErrorMessages>? localizer = null,
        ILogger? logger = null,
        string? toolName = null,
        IEnumerable<IMcpExceptionMapper>? exceptionMappers = null,
        IMcpNextStepResolver? nextSteps = null,
        JsonSerializerOptions? jsonOptions = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return FromResponse(await action(), nextSteps, toolName, jsonOptions);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return FromException(ex, localizer, logger, toolName, exceptionMappers, nextSteps, jsonOptions);
        }
    }

    public static CallToolResult FromException(
        Exception exception,
        IStringLocalizer<ErrorMessages>? localizer = null,
        ILogger? logger = null,
        string? toolName = null,
        IEnumerable<IMcpExceptionMapper>? exceptionMappers = null,
        IMcpNextStepResolver? nextSteps = null,
        JsonSerializerOptions? jsonOptions = null)
    {
        McpErrorDescriptor? descriptor = null;

        if (exceptionMappers is not null)
        {
            foreach (var mapper in exceptionMappers.OrderBy(m => m.Order))
            {
                descriptor = mapper.Map(exception, localizer);
                if (descriptor is not null)
                    break;
            }
        }

        descriptor ??= DefaultMcpExceptionMapper.MapDefault(exception, localizer);

        if (descriptor.ShouldLogError)
            logger?.LogError(exception, "Unhandled exception while executing MCP tool '{ToolName}'.", toolName ?? "unknown");

        return Error(
            descriptor.ErrorCode,
            descriptor.Message,
            descriptor.Errors,
            descriptor.NextStep,
            exception,
            nextSteps,
            toolName,
            jsonOptions);
    }
}
