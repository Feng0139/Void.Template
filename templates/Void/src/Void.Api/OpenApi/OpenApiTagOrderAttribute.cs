namespace Void.Api.OpenApi;

/// <summary>
/// Declares the display order of a controller's tag in the OpenAPI document / Scalar UI.
/// Lower values appear first.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class OpenApiTagOrderAttribute(int order) : Attribute
{
    public int Order { get; } = order;
}
