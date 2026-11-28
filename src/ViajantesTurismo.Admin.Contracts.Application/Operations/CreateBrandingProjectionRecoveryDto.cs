namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Requests a confirmed start of Admin Branding projection recovery.</summary>
public sealed record CreateBrandingProjectionRecoveryDto
{
    /// <summary>Gets the identifier reused when retrying the same request.</summary>
    public Guid RequestId
    {
        get; init;
    }

    /// <summary>Gets whether the Admin confirmed that document generation stops until the reseed.</summary>
    public bool Confirmed
    {
        get; init;
    }

    /// <summary>Gets the reason to retain in the recovery audit.</summary>
    public string? Reason
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "CreateBrandingProjectionRecoveryDto [redacted]";
}
