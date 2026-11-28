namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>The stored body of one message, returned only to an audited Admin request.</summary>
public sealed record MessagingBodyDto
{
    /// <summary>Gets the event identifier assigned by the producer.</summary>
    public required string EventId
    {
        get; init;
    }

    /// <summary>Gets the registered event type.</summary>
    public required string EventType
    {
        get; init;
    }

    /// <summary>Gets the declared media type of the payload, when the envelope recorded one.</summary>
    public required string? DataContentType
    {
        get; init;
    }

    /// <summary>Gets how the payload text is encoded.</summary>
    public required string PayloadEncoding
    {
        get; init;
    }

    /// <summary>Gets the stored payload text.</summary>
    public required string Payload
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "MessagingBodyDto [redacted]";
}
