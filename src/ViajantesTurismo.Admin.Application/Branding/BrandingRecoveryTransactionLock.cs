namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>Names the transaction lock that serializes every Admin recovery request on the single projection fence.</summary>
internal static class BrandingRecoveryTransactionLock
{
    /// <summary>The lock name.</summary>
    public const string Name = "admin:branding-projection-recovery";
}
