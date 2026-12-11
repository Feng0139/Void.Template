namespace Void.Message.Attributes;

/// <summary>
/// Marks a controller or action as exempt from RBAC endpoint permission checks
/// (authentication via <c>[Authorize]</c> still applies).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SkipPermissionCheckAttribute : Attribute;
