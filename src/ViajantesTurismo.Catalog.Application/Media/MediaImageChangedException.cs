namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>
/// Indicates that a stored photo is no longer the version that a save is based on.
/// </summary>
public sealed class MediaImageChangedException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MediaImageChangedException"/> class.
    /// </summary>
    public MediaImageChangedException()
        : base("The media image was changed or deleted after it was read.")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MediaImageChangedException"/> class.
    /// </summary>
    /// <param name="message">The conflict message.</param>
    public MediaImageChangedException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MediaImageChangedException"/> class.
    /// </summary>
    /// <param name="message">The conflict message.</param>
    /// <param name="innerException">The database exception that caused the conflict.</param>
    public MediaImageChangedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
