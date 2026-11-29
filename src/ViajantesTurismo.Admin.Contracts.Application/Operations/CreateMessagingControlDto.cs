namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Requests one confirmed and audited messaging control for a single event.</summary>
public sealed record CreateMessagingControlDto
{
    /// <summary>Gets the identifier reused when retrying the same request.</summary>
    public Guid RequestId
    {
        get;
        init;
    }

    /// <summary>Gets whether the operator confirmed the control.</summary>
    public bool Confirmed
    {
        get;
        init;
    }

    /// <summary>Gets the reason to retain in the private messaging control audit.</summary>
    public string? Reason
    {
        get;
        init;
    }

    /// <inheritdoc />
    public override string ToString() => "CreateMessagingControlDto [redacted]";
}
