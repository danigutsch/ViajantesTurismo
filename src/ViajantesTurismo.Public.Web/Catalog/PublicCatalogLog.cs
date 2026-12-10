namespace ViajantesTurismo.Public.Web.Catalog;

/// <summary>Source-generated log messages for public Catalog API reads that leave a public page or media request on its unavailable fallback.</summary>
internal static partial class PublicCatalogLog
{
    [LoggerMessage(
        EventId = 1,
        EventName = nameof(CatalogRequestFailed),
        Level = LogLevel.Warning,
        Message = "Public Catalog request {CatalogOperation} failed with {FailureType} (request error {HttpRequestError}).")]
    public static partial void CatalogRequestFailed(
        this ILogger logger,
        string catalogOperation,
        string failureType,
        HttpRequestError httpRequestError);

    [LoggerMessage(
        EventId = 2,
        EventName = nameof(CatalogRequestCanceled),
        Level = LogLevel.Warning,
        Message = "Public Catalog request {CatalogOperation} was canceled before the public site request ended ({FailureType}).")]
    public static partial void CatalogRequestCanceled(this ILogger logger, string catalogOperation, string failureType);
}
