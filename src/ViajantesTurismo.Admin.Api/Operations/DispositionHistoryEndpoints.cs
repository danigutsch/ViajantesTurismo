using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.MalwareScanning;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Admin.Api.Documents;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.ServiceDefaults;

namespace ViajantesTurismo.Admin.Api.Operations;

/// <summary>
/// Maps the Admin-only operator surface of the document disposition history: recording its completeness watermark,
/// exporting it to a file and replaying such a file into a restored database. The application produces and consumes the
/// file; where it is kept is the deployment's decision.
/// </summary>
internal static class DispositionHistoryEndpoints
{
    private const string RoundTripFormat = "O";
    private const string BackupPointField = "backupPoint";
    private const string SinceField = "since";

    /// <summary>Registers the watermark, export and replay operations under one Admin-only permission.</summary>
    /// <param name="app">The Admin API under configuration.</param>
    public static void MapDispositionHistoryEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var operations = app.MapOperationsGroup(AdminAuthorization.DispositionHistory);
        operations.MapPost("/disposition-history/watermarks", RecordWatermark)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("RecordDocumentDispositionWatermark",
                "Records that the document disposition history is complete up to a UTC instant at least 15 minutes in the past. A point before the latest watermark is a conflict.",
                "Records a disposition history watermark.");
        operations.MapPost("/disposition-history/export", Export)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces<DocumentDispositionHistoryExportDto>(StatusCodes.Status200OK, ContractConstants.DispositionHistoryExportContentType)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("ExportDocumentDispositionHistory",
                "Returns the document disposition history up to its latest completeness watermark as a JSON file with a format version, an entry count, a content hash and an authentication tag under the signing key of the deployment. The file holds identifiers, codes and times only; the actor and data-subject customer identifiers in it are opaque identifiers of people. The optional since is an ISO 8601 round-trip UTC instant; without it the whole history is exported. History without a watermark or too long for one file, and a host without a signing key, are conflicts. The export is audited.",
                "Exports the disposition history.");
        operations.MapPost("/disposition-history/replay", Replay)
            .RequireRateLimiting(AdminSecurityBaseline.ImportRateLimitPolicy)
            .Accepts<DocumentDispositionHistoryExportDto>(ContractConstants.DispositionHistoryExportContentType)
            .Produces(StatusCodes.Status429TooManyRequests)
            .Produces(StatusCodes.Status504GatewayTimeout)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithMetadata(new RequestSizeLimitAttribute(ContractConstants.DispositionHistoryExportMaxFileBytes))
            .WithAdminMetadata("ReplayDocumentDispositionHistory",
                "Replays an exported disposition history file into a restored database so purged and erased records stay removed and holds, finalizations, voids and data-subject request cases match the history. The required backupPoint is the recovery point of the restored backup as an ISO 8601 round-trip UTC instant. A file that fails its format, count, hash, authentication tag or entry checks, or that names an unknown signing key, is a validation problem; a file that does not cover the backup point, that ends before the watermark the database already holds, or that lacks history the database holds is a conflict. Nothing changes when the replay is refused, and repeating a replay changes nothing. The replay is audited.",
                "Replays a disposition history export after a restore.")
            .WithRequestTimeout(ApiRequestLimits.MultipartUploadTimeoutPolicy);
    }

    private static async Task<Results<Ok<GetDocumentDispositionWatermarkDto>, UnauthorizedHttpResult, ValidationProblem, Conflict<ProblemDetails>>> RecordWatermark(
        [FromBody] CreateDocumentDispositionWatermarkDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct)
    {
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await sender.Send(new RecordDocumentDispositionWatermarkCommand(input.CompleteThrough, actorId), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(DocumentDispositionHistoryExportMapper.MapToWatermarkDto(result.Value.ToExport())),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected disposition history watermark result.")
        };
    }

    private static async Task<Results<FileContentHttpResult, ValidationProblem, Conflict<ProblemDetails>>> Export(
        [FromQuery] string? since,
        [FromServices] ISender sender,
        [FromServices] IOptions<HttpJsonOptions> jsonOptions,
        HttpContext context,
        CancellationToken ct)
    {
        DateTimeOffset? start = null;
        if (!string.IsNullOrEmpty(since))
        {
            if (!TryParseUtcInstant(since, out var parsed))
            {
                return InvalidInstant(SinceField);
            }

            start = parsed;
        }

        var exported = await sender.Send(new ExportDocumentDispositionHistoryCommand(start, DocumentEndpoints.CreateAuditContext(context)), ct);
        if (exported.IsFailure)
        {
            return exported.Status == ResultStatus.Invalid ? exported.ToValidationProblem() : exported.ToConflict();
        }

        var file = DispositionHistoryFile.Write(exported.Value, jsonOptions.Value.SerializerOptions);
        if (file.IsFailure)
        {
            return file.ToConflict();
        }

        context.Response.Headers.XContentTypeOptions = "nosniff";
        return TypedResults.Bytes(
            file.Value, ContractConstants.DispositionHistoryExportContentType, DispositionHistoryFile.FileName(exported.Value), enableRangeProcessing: false);
    }

    private static async Task<Results<Ok<GetDocumentDispositionReplayDto>, ValidationProblem, Conflict<ProblemDetails>, ProblemHttpResult>> Replay(
        [FromQuery] string? backupPoint,
        [FromServices] ISender sender,
        [FromServices] IMalwareScanner scanner,
        [FromServices] IOptions<HttpJsonOptions> jsonOptions,
        [FromServices] ILogger<DispositionHistoryEndpointsCategory> logger,
        HttpContext context,
        CancellationToken ct)
    {
        if (!TryParseUtcInstant(backupPoint, out var recoveryPoint))
        {
            return InvalidInstant(BackupPointField);
        }

        var auditContext = DocumentEndpoints.CreateAuditContext(context);
        var file = await DispositionHistoryFile.Read(
            context.Request.Body, context.Request.ContentType, scanner, jsonOptions.Value.SerializerOptions, logger, ct);
        if (file.IsFailure)
        {
            return file.Status == ResultStatus.Invalid
                ? file.ToValidationProblem()
                : TypedResults.Problem(file.ErrorDetails?.Detail, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var replayed = await sender.Send(new ReplayDocumentDispositionHistoryExportCommand(recoveryPoint, file.Value, auditContext), ct);
        return replayed.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(replayed.Value),
            ResultStatus.Invalid => replayed.ToValidationProblem(),
            ResultStatus.Conflict => replayed.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected disposition history replay result.")
        };
    }

    private static bool TryParseUtcInstant(string? value, out DateTimeOffset instant) =>
        DateTimeOffset.TryParseExact(value, RoundTripFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out instant)
        && instant.Offset == TimeSpan.Zero;

    private static ValidationProblem InvalidInstant(string field) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [field] = ["Provide an ISO 8601 round-trip UTC instant."],
        });
}
