namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>The delivery state of one message in the Catalog transport.</summary>
/// <param name="Processed">Whether the consumer acknowledged the message.</param>
/// <param name="FailedAttempts">The number of failed attempts.</param>
/// <param name="AttemptedAt">The time of the last failed attempt.</param>
/// <param name="RetryAt">The earliest time of the next attempt.</param>
/// <param name="Poisoned">Whether the message used all attempts and waits for an operator.</param>
internal readonly record struct CatalogTransportDelivery(
    bool Processed, int FailedAttempts, DateTimeOffset? AttemptedAt, DateTimeOffset? RetryAt, bool Poisoned);
