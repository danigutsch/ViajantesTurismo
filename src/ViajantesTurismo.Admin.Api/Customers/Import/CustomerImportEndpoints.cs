using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SharedKernel.IO;
using SharedKernel.MalwareScanning;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.ServiceDefaults;

namespace ViajantesTurismo.Admin.Api.Customers.Import;

/// <summary>
/// Defines endpoints for bulk customer import operations.
/// </summary>
internal static class CustomerImportEndpoints
{
    private const string InvalidScannerResultMessage = "Customer import file did not pass malware scanning.";
    private const string ScannerUnavailableMessage = "Customer import scanner is unavailable.";

    /// <summary>
    /// Largest import content held in memory before a non-seekable upload spools to a private temporary file. It equals the
    /// one mebibyte import maximum, so any accepted non-seekable upload stays in memory; a seekable upload is read in place.
    /// </summary>
    private const int SpoolMemoryThresholdBytes = (int)ContractConstants.CustomerImportMaxFileBytes;

    /// <summary>
    /// Maps all customer import endpoints to the application.
    /// </summary>
    /// <param name="app">The web application builder.</param>
    public static WebApplication MapCustomerImportEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var importGroup = app.MapCustomerImportsGroup()
            .RequireRateLimiting(AdminSecurityBaseline.ImportRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.CustomerImport);

        importGroup.MapPost("/", ImportCustomers)
            .WithName("ImportCustomers")
            .WithDescription("Imports customers from a CSV file.")
            .WithSummary("Imports customers from a CSV file.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status504GatewayTimeout)
            .WithMetadata(
                new RequestSizeLimitAttribute(ContractConstants.CustomerImportMaxRequestBytes),
                new RequestFormLimitsAttribute
                {
                    MultipartBodyLengthLimit = ContractConstants.CustomerImportMaxFileBytes,
                    ValueCountLimit = 1
                })
            .WithRequestTimeout(ApiRequestLimits.MultipartUploadTimeoutPolicy)
            .DisableAntiforgery();

        importGroup.MapPost("/commit", CommitImportWithResolutions)
            .WithName("CommitImportWithResolutions")
            .WithDescription("Commits customer import applying conflict resolutions.")
            .WithSummary("Commits customer import applying conflict resolutions.")
            .Accepts<CommitCustomerImportFormDto>("multipart/form-data")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status504GatewayTimeout)
            .WithMetadata(
                new RequestSizeLimitAttribute(ContractConstants.CustomerImportMaxRequestBytes),
                new RequestFormLimitsAttribute
                {
                    MultipartBodyLengthLimit = ContractConstants.CustomerImportMaxFileBytes,
                    ValueCountLimit = 2
                })
            .WithRequestTimeout(ApiRequestLimits.MultipartUploadTimeoutPolicy)
            .DisableAntiforgery();

        return app;
    }

    private static async ValueTask<Results<Ok<ImportResultDto>, ProblemHttpResult>> ImportCustomers(
        [Required]
        IFormFile? file,
        [FromServices] IMalwareScanner scanner,
        [FromServices] ILogger<CustomerImportEndpointsCategory> logger,
        [FromServices] CustomerImportWorkflowService workflow,
        [FromServices] CustomerImportTelemetry telemetry,
        CancellationToken ct) =>
        await ProcessImport(file, null, CustomerImportTelemetry.Operation.Import, scanner, logger, workflow, telemetry, ct);

    private static async ValueTask<Results<Ok<ImportResultDto>, ProblemHttpResult>> CommitImportWithResolutions(
        [AsParameters] CommitCustomerImportFormDto form,
        [FromServices] IMalwareScanner scanner,
        [FromServices] ILogger<CustomerImportEndpointsCategory> logger,
        [FromServices] CustomerImportWorkflowService workflow,
        [FromServices] CustomerImportTelemetry telemetry,
        CancellationToken ct) =>
        await ProcessImport(form.File, form.ConflictResolutions, CustomerImportTelemetry.Operation.Commit, scanner, logger, workflow, telemetry, ct);

    private static async ValueTask<Results<Ok<ImportResultDto>, ProblemHttpResult>> ProcessImport(
        IFormFile? file,
        string? resolutions,
        CustomerImportTelemetry.Operation operation,
        IMalwareScanner scanner,
        ILogger<CustomerImportEndpointsCategory> logger,
        CustomerImportWorkflowService workflow,
        CustomerImportTelemetry telemetry,
        CancellationToken ct)
    {
        var start = Stopwatch.GetTimestamp();
        var outcome = CustomerImportTelemetry.Outcome.Failed;
        try
        {
            if (!TryValidateImportFile(file, out var problem))
            {
                outcome = CustomerImportTelemetry.Outcome.Rejected;
                return TypedResults.Problem(
                    detail: problem.Detail,
                    title: problem.Title,
                    statusCode: problem.Status);
            }

            if (resolutions is not null
                && Encoding.UTF8.GetByteCount(resolutions) > ContractConstants.CustomerImportConflictResolutionsMaxBytes)
            {
                outcome = CustomerImportTelemetry.Outcome.Rejected;
                return TypedResults.Problem(
                    detail: "Customer import conflict resolutions exceed the allowed size.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var csvResult = await ReadCsv(file, scanner, logger, ct);
            if (csvResult.IsFailure)
            {
                outcome = csvResult.Status == ResultStatus.Invalid
                    ? CustomerImportTelemetry.Outcome.Rejected
                    : CustomerImportTelemetry.Outcome.Failed;
                return CreateScanProblem(csvResult);
            }

            var result = operation == CustomerImportTelemetry.Operation.Import
                ? await workflow.Import(csvResult.Value, ct)
                : await workflow.Commit(csvResult.Value, ConflictResolutionSerialization.Parse(resolutions), ct);
            outcome = result.SuccessCount == 0
                && (result.ErrorCount > 0 || result.ErrorRows is { Count: > 0 } || result.Conflicts is { Count: > 0 })
                ? CustomerImportTelemetry.Outcome.Rejected
                : CustomerImportTelemetry.Outcome.Completed;

            return TypedResults.Ok(result);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            outcome = CustomerImportTelemetry.Outcome.Canceled;
            throw;
        }
        finally
        {
            telemetry.Record(operation, outcome, file?.Length ?? 0, start);
        }
    }

    /// <summary>Reads the uploaded CSV into memory within the size limit and scans it, returning UTF-8 bytes, failing closed on invalid or unscannable files.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Untrusted uploads must fail closed when a scanner implementation cannot make a decision.")]
    internal static async Task<Result<ReadOnlyMemory<byte>>> ReadCsv(IFormFile file, IMalwareScanner scanner, ILogger logger, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(scanner);
        ArgumentNullException.ThrowIfNull(logger);

        await using var source = file.OpenReadStream();
        SeekableContent lease;
        try
        {
            lease = await SeekableContent.Create(
                source,
                ContractConstants.CustomerImportMaxFileBytes,
                SpoolMemoryThresholdBytes,
                ct).ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
            return InvalidFile(nameof(file));
        }

        await using var ownedLease = lease.ConfigureAwait(false);
        var content = lease.Content;
        if (content.Length != file.Length)
        {
            return InvalidFile(nameof(file));
        }

        MalwareScanResult scanResult;
        try
        {
            scanResult = await scanner.Scan(content, content.Length, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.CustomerImportScannerFailed(exception.GetType().Name);
            return Result.Unavailable<ReadOnlyMemory<byte>>(ScannerUnavailableMessage);
        }

        if (scanResult.Status is MalwareScanStatus.Rejected)
        {
            return Result.Invalid<ReadOnlyMemory<byte>>(InvalidScannerResultMessage, nameof(file), InvalidScannerResultMessage);
        }

        if (scanResult.Status is not (MalwareScanStatus.Passed or MalwareScanStatus.Disabled))
        {
            return Result.Unavailable<ReadOnlyMemory<byte>>(ScannerUnavailableMessage);
        }

        return Result.Ok(await Utf8Content(content, ct).ConfigureAwait(false));
    }

    /// <summary>Returns the content as UTF-8 bytes without a byte order mark, transcoding UTF-16 input.</summary>
    private static async ValueTask<ReadOnlyMemory<byte>> Utf8Content(Stream content, CancellationToken ct)
    {
        content.Position = 0;
        var bytes = new byte[(int)content.Length];
        await content.ReadExactlyAsync(bytes, ct).ConfigureAwait(false);
        var preamble = Encoding.UTF8.Preamble;
        if (bytes.AsSpan().StartsWith(preamble))
        {
            return bytes.AsMemory(preamble.Length);
        }

        if (bytes.AsSpan().StartsWith<byte>([0xFE, 0xFF]) || bytes.AsSpan().StartsWith<byte>([0xFF, 0xFE]))
        {
            content.Position = 0;
            using var reader = new StreamReader(content, leaveOpen: true);
            return Encoding.UTF8.GetBytes(await reader.ReadToEndAsync(ct).ConfigureAwait(false));
        }

        return bytes;
    }

    private static Result<ReadOnlyMemory<byte>> InvalidFile(string field) =>
        Result.Invalid<ReadOnlyMemory<byte>>(
            "Invalid customer import file.",
            field,
            "Upload a CSV file that meets the documented import requirements.");

    private static ProblemHttpResult CreateScanProblem(Result<ReadOnlyMemory<byte>> result)
    {

        var isInvalid = result.Status is ResultStatus.Invalid;
        return TypedResults.Problem(
            detail: result.ErrorDetails?.Detail ?? ScannerUnavailableMessage,
            title: isInvalid ? "Invalid customer import file." : "Customer import scanner unavailable.",
            statusCode: isInvalid ? StatusCodes.Status400BadRequest : StatusCodes.Status503ServiceUnavailable);
    }

    /// <summary>Checks that the upload is a non-empty CSV within the size limit with an allowed content type; otherwise returns a problem.</summary>
    internal static bool TryValidateImportFile([NotNullWhen(true)] IFormFile? file, [NotNullWhen(false)] out ProblemDetails? problem)
    {
        if (file is null || file.Length <= 0 || file.Length > ContractConstants.CustomerImportMaxFileBytes || !IsAllowedCsv(file))
        {
            problem = CreateImportFileProblem();
            return false;
        }

        problem = null;
        return true;
    }

    private static bool IsAllowedCsv(IFormFile file)
    {
        var contentType = MediaTypeHeaderValue.TryParse(file.ContentType, out var mediaType)
            ? mediaType.MediaType.Value
            : file.ContentType;

        return ContractConstants.CustomerImportAllowedContentTypes.Any(allowedContentType =>
                allowedContentType.Equals(contentType, StringComparison.OrdinalIgnoreCase))
            && Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase);
    }

    private static ProblemDetails CreateImportFileProblem()
    {
        return new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid customer import file.",
            Detail = "Upload a CSV file that meets the documented import requirements."
        };
    }
}
