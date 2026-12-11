namespace Void.Core.Options;

/// <summary>
/// Model Context Protocol (MCP) Server configuration for Streamable HTTP transport.
/// </summary>
public sealed class McpOptions
{
    /// <summary>Whether the MCP Server endpoint is enabled.</summary>
    public bool Enable { get; init; } = true;

    /// <summary>Route path where the Streamable HTTP MCP endpoint is mapped.</summary>
    public string Path { get; init; } = "/mcp";

    /// <summary>Server name advertised in MCP <c>ServerInfo</c>.</summary>
    public string ServerName { get; init; } = "Void.Template";

    /// <summary>Server version advertised in MCP <c>ServerInfo</c>.</summary>
    public string ServerVersion { get; init; } = "1.0.0";

    /// <summary>Optional instructions provided to connected MCP clients.</summary>
    public string? ServerInstructions { get; init; }

    /// <summary>
    /// Maximum characters returned in a single MCP tool text payload before truncating safely
    /// with a <c>nextStep</c> hint to narrow the query. Set to 0 or negative to disable truncation.
    /// </summary>
    public int MaxResultChars { get; init; } = 32_768;

    /// <summary>
    /// Whether the HTTP transport runs in stateless mode (no per-client session state,
    /// suitable for horizontal scaling without session affinity).
    /// </summary>
    public bool Stateless { get; init; } = true;
}
