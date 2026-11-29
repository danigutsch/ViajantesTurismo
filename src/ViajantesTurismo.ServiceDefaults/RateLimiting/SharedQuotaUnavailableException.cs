namespace ViajantesTurismo.ServiceDefaults.RateLimiting;

/// <summary>Thrown when the shared quota store cannot answer, so the caller decides how the request is admitted.</summary>
public sealed class SharedQuotaUnavailableException : Exception
{
    /// <summary>Creates the exception with a default message.</summary>
    public SharedQuotaUnavailableException()
        : base("The shared quota store is unavailable.")
    {
    }

    /// <summary>Creates the exception with the given message.</summary>
    /// <param name="message">The message.</param>
    public SharedQuotaUnavailableException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with the given message and the store failure.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The store failure.</param>
    public SharedQuotaUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
