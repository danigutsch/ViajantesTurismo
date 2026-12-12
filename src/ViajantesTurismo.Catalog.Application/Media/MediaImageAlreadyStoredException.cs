namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>
/// Indicates that another upload stored an image with the same identifier first.
/// </summary>
public sealed class MediaImageAlreadyStoredException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MediaImageAlreadyStoredException"/> class.
    /// </summary>
    public MediaImageAlreadyStoredException()
        : base("An image with this identifier is already stored.")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MediaImageAlreadyStoredException"/> class.
    /// </summary>
    /// <param name="message">The conflict message.</param>
    public MediaImageAlreadyStoredException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MediaImageAlreadyStoredException"/> class.
    /// </summary>
    /// <param name="message">The conflict message.</param>
    /// <param name="innerException">The database exception that caused the conflict.</param>
    public MediaImageAlreadyStoredException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
