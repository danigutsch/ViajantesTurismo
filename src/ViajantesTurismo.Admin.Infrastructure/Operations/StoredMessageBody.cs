namespace ViajantesTurismo.Admin.Infrastructure.Operations;

/// <summary>Materializes the body columns selected by <see cref="MessagingBodySql" />.</summary>
internal sealed class StoredMessageBody
{
    /// <summary>Gets the stored event identifier.</summary>
    public string EventId { get; init; } = string.Empty;

    /// <summary>Gets the stored event type.</summary>
    public string EventType { get; init; } = string.Empty;

    /// <summary>Gets the stored payload media type, when recorded.</summary>
    public string? DataContentType
    {
        get; init;
    }

    /// <summary>Gets the stored payload encoding name.</summary>
    public string PayloadEncoding { get; init; } = string.Empty;

    /// <summary>Gets the stored payload text.</summary>
    public string Payload { get; init; } = string.Empty;

    /// <inheritdoc />
    public override string ToString() => "StoredMessageBody [redacted]";
}
