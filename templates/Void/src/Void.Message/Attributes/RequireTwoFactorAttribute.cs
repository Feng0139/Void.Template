namespace Void.Message.Attributes;

/// <summary>
/// Marks a Mediator command or query as requiring a two-factor authenticated session
/// whenever the current account has two-factor authentication enabled.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequireTwoFactorAttribute : Attribute;
