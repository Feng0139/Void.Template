using System.Text.Json;

namespace Void.Api.Mcp;

/// <summary>
/// Configurable JSON serialization options shared by MCP tool argument binding and result payloads.
/// </summary>
public sealed class McpJsonOptions
{
    public JsonSerializerOptions SerializerOptions { get; } = McpToolResult.CreateDefaultJsonOptions();
}
