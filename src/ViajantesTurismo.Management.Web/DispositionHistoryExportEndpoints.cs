using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.HttpClients;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;
using ContractConstants = ViajantesTurismo.Admin.Contracts.Application.ContractConstants;

namespace ViajantesTurismo.Management.Web;

/// <summary>
/// Downloads a disposition history export. The page posts an ordinary form here, so the browser saves the attachment
/// without script, and a refusal returns the browser to the page with a reason code only.
/// </summary>
internal static class DispositionHistoryExportEndpoints
{
    /// <summary>The route of the page that offers the export.</summary>
    internal const string PagePath = "/operations/disposition-history";

    /// <summary>The route the export form posts to.</summary>
    internal const string ExportPath = "/operations/disposition-history/export";

    /// <summary>The form field that carries the optional start of the export.</summary>
    internal const string SinceField = "since";

    /// <summary>The query parameter that carries the reason code of a refused export back to the page.</summary>
    internal const string OutcomeParameter = "export";

    /// <summary>The start was not a UTC instant; the Admin API was not called.</summary>
    internal const string InvalidSince = "invalid-since";

    /// <summary>The Admin API refused the start.</summary>
    internal const string RefusedSince = "refused-since";

    /// <summary>No watermark, a history too long for one file, or no signing key.</summary>
    internal const string Conflict = "conflict";

    /// <summary>The session may not export.</summary>
    internal const string Denied = "denied";

    /// <summary>The Admin API rate limit refused the request.</summary>
    internal const string Busy = "busy";

    /// <summary>The export could not be produced for another reason.</summary>
    internal const string Unavailable = "unavailable";

    /// <summary>
    /// Registers the Admin-only export within the private Operations response policy. The form field makes the endpoint
    /// require a valid antiforgery token; the Admin API audits each export.
    /// </summary>
    internal static void MapDispositionHistoryExport(this IEndpointRouteBuilder app)
    {
        // WHY: A literal route keeps the endpoint in the generated route map; it equals ExportPath, which the page posts to.
        app.MapPost("/operations/disposition-history/export", Export)
            .WithName("ExportDispositionHistory")
            .RequireAuthorization(new AuthorizeAttribute { Roles = DocumentMaintenanceAccess.AdminRole });
    }

    private static async Task<IResult> Export(
        [FromForm(Name = SinceField)] string? since,
        [FromServices] IDispositionHistoryApiClient historyApi,
        HttpContext context,
        CancellationToken ct)
    {
        DateTimeOffset? start = null;
        if (!string.IsNullOrWhiteSpace(since))
        {
            if (!OperationsInstant.TryParse(since, out var parsed))
            {
                return Refuse(context, InvalidSince);
            }

            start = parsed;
        }

        HttpOutcome<DispositionHistoryExportFile> outcome;
        try
        {
            outcome = await historyApi.Export(start, ct);
        }
        catch (UserTokenUnavailableException)
        {
            return Refuse(context, Denied);
        }

        if (outcome is { Kind: HttpOutcomeKind.Succeeded, Value: { } file })
        {
            // WHY: The response owns the upstream stream and copies it to the browser without holding the file in memory.
            context.Response.RegisterForDisposeAsync(file);
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return TypedResults.Stream(file.Content, ContractConstants.DispositionHistoryExportContentType, file.FileName, enableRangeProcessing: false);
        }

        return Refuse(context, outcome.Kind switch
        {
            HttpOutcomeKind.ValidationProblem => RefusedSince,
            HttpOutcomeKind.Conflict => Conflict,
            HttpOutcomeKind.Unauthorized or HttpOutcomeKind.Forbidden => Denied,
            _ when outcome.StatusCode == System.Net.HttpStatusCode.TooManyRequests => Busy,
            _ => Unavailable,
        });
    }

    // 303 makes the browser read the page with GET after the POST. The code is one of the constants above, never input.
    private static StatusCodeHttpResult Refuse(HttpContext context, string code)
    {
        context.Response.Headers.Location = $"{PagePath}?{OutcomeParameter}={code}";
        return TypedResults.StatusCode(StatusCodes.Status303SeeOther);
    }
}
