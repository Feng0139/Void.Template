namespace Void.Message.Constants.Identity;

public static class TwoFactorClaimTypes
{
    /// <summary>RFC 8176 / OIDC Authentication Methods References claim.</summary>
    public const string Amr = "amr";

    /// <summary>Standard AMR value indicating multi-factor authentication was satisfied.</summary>
    public const string MfaMethod = "mfa";

    /// <summary>Boolean claim indicating whether two-factor authentication was enabled on the account at issuance.</summary>
    public const string TwoFactorEnabled = "mfa_enabled";
}
