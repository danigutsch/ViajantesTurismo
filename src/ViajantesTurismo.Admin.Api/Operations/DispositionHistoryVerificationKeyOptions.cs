namespace ViajantesTurismo.Admin.Api.Operations;

/// <summary>One key that only verifies disposition history exports signed before the deployment changed its key.</summary>
internal sealed class DispositionHistoryVerificationKeyOptions
{
    /// <summary>Gets or sets the identifier the earlier exports record.</summary>
    public string? KeyId
    {
        get; set;
    }

    /// <summary>Gets or sets the base64 key material, at least 32 bytes. It is a secret.</summary>
    public string? Key
    {
        get; set;
    }

    /// <summary>Returns the type name only, never the key material.</summary>
    public override string ToString() => $"{nameof(DispositionHistoryVerificationKeyOptions)} [redacted]";
}
