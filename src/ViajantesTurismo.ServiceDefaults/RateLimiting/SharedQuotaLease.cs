using System.Threading.RateLimiting;

namespace ViajantesTurismo.ServiceDefaults.RateLimiting;

/// <summary>The outcome of a shared quota decision, with the time until the window resets when it was refused.</summary>
internal sealed class SharedQuotaLease(bool isAcquired, TimeSpan? retryAfter) : RateLimitLease
{
    /// <summary>A refusal without metadata; it sends the rate-limiting middleware on to the asynchronous shared decision.</summary>
    public static readonly SharedQuotaLease Deferred = new(isAcquired: false, retryAfter: null);

    /// <summary>An admission.</summary>
    public static readonly SharedQuotaLease Admitted = new(isAcquired: true, retryAfter: null);

    /// <inheritdoc />
    public override bool IsAcquired => isAcquired;

    /// <inheritdoc />
    public override IEnumerable<string> MetadataNames => retryAfter is null ? [] : [MetadataName.RetryAfter.Name];

    /// <inheritdoc />
    public override bool TryGetMetadata(string metadataName, out object? metadata)
    {
        if (retryAfter is { } value && metadataName == MetadataName.RetryAfter.Name)
        {
            metadata = value;
            return true;
        }

        metadata = null;
        return false;
    }
}
