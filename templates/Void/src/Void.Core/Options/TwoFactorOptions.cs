namespace Void.Core.Options;

/// <summary>Two-factor authentication (TOTP + recovery codes) configuration. Bound from the "TwoFactor" section.</summary>
public sealed class TwoFactorOptions
{
    /// <summary>Issuer label shown in authenticator apps; falls back to Jwt:Issuer when omitted.</summary>
    public string Issuer { get; init; } = string.Empty;

    /// <summary>Pending TOTP setup lifetime in minutes before requiring a new setup.</summary>
    public int SetupExpireMinutes { get; init; } = 10;

    /// <summary>Allowed 30-second time step drift on each side (±drift).</summary>
    public int AllowedTimeStepDrift { get; init; } = 1;

    /// <summary>Number of single-use recovery codes issued on enable or regenerate.</summary>
    public int RecoveryCodeCount { get; init; } = 8;
}
