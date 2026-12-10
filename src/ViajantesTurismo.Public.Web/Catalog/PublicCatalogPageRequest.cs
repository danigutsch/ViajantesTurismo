using SharedKernel.HttpClients;

namespace ViajantesTurismo.Public.Web.Catalog;

/// <summary>Sends the public Catalog API request of a page and turns transport exceptions into logged failure outcomes.</summary>
internal static class PublicCatalogPageRequest
{
    /// <summary>
    /// Sends <paramref name="request" /> with <paramref name="ct" />. An <see cref="HttpRequestException" /> becomes a
    /// <see cref="HttpOutcomeKind.TransportFailure" /> outcome, and a cancellation the page request did not cause, such as an
    /// upstream timeout, becomes a <see cref="HttpOutcomeKind.TimedOut" /> outcome; both are logged as warnings with the failure
    /// type only. A cancellation of the page request itself propagates.
    /// </summary>
    /// <param name="logger">The page logger.</param>
    /// <param name="catalogOperation">The name of the Catalog API operation, logged to identify the failed read.</param>
    /// <param name="request">The Catalog API call.</param>
    /// <param name="ct">The page request's cancellation token.</param>
    /// <typeparam name="TValue">The response value type.</typeparam>
    /// <returns>The outcome of the call, or the failure outcome that replaces its exception.</returns>
    public static async Task<HttpOutcome<TValue>> Send<TValue>(
        ILogger logger,
        string catalogOperation,
        Func<CancellationToken, Task<HttpOutcome<TValue>>> request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogOperation);
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            return await request(ct);
        }
        catch (OperationCanceledException exception) when (!ct.IsCancellationRequested)
        {
            logger.CatalogRequestCanceled(catalogOperation, exception.GetType().Name);
            return new HttpOutcome<TValue> { Kind = HttpOutcomeKind.TimedOut };
        }
        catch (HttpRequestException exception)
        {
            logger.CatalogRequestFailed(catalogOperation, exception.GetType().Name, exception.HttpRequestError);
            return new HttpOutcome<TValue> { Kind = HttpOutcomeKind.TransportFailure };
        }
    }
}
