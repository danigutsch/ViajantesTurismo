using SharedKernel.AspNetCore.Authentication;
using SharedKernel.Idempotency.AspNetCore;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.Admin.Api.Documents;

/// <summary>Defines Admin-only endpoints for generated document lifecycle operations.</summary>
internal static class DocumentEndpoints
{
    /// <summary>Maps generated-document endpoints to the Admin API.</summary>
    public static void MapDocumentEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var documentsGroup = app.MapDocumentsGroup().ObserveDocumentOperations();
        MapGeneration(documentsGroup);
        MapReview(documentsGroup);
        MapLifecycle(documentsGroup);
    }

    private static void MapGeneration(RouteGroupBuilder documentsGroup)
    {
        documentsGroup.MapPost("/bookings/{bookingId:guid}/contract-drafts", GenerateContractDraft)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithAdminMetadata("GenerateDocumentContractDraft", "Generates the server-selected contract draft for an eligible booking in the optional locale query value, or in the template's declared locale when it is omitted. A locale the template is not written in is rejected without fallback.", "Generates a contract draft.");

        documentsGroup.MapPost("/bookings/{bookingId:guid}/partner-briefings", GeneratePartnerBriefing)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithAdminMetadata("GenerateDocumentPartnerBriefing", "Generates the server-selected partner briefing draft for an eligible booking. The partner allowlist omits customer personal data. A locale the template is not written in is rejected without fallback.", "Generates a partner briefing.");

        documentsGroup.MapGet("/bookings/{bookingId:guid}", ListDocumentsOfBooking)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<IReadOnlyList<GetDocumentSummaryDto>>()
            .WithAdminMetadata("ListBookingDocuments", "Lists every revision of the contract and partner briefing of a booking, newest revision first, without document content. Payment instructions have their own route. A booking without documents gives an empty list.", "Lists a booking's documents.");

        documentsGroup.MapPost("/tours/{tourId:guid}/presentations", GenerateTourPresentation)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithAdminMetadata("GenerateDocumentTourPresentation", "Generates the server-selected tour presentation draft from tour itinerary, inclusions and pricing. It belongs to the tour, not a booking. A locale the template is not written in is rejected without fallback.", "Generates a tour presentation.");
    }

    private static void MapReview(RouteGroupBuilder documentsGroup)
    {
        documentsGroup.MapGet("/{id:guid}", GetDocumentById)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .WithAdminMetadata("GetDocumentById", "Retrieves one generated document revision.", "Retrieves a document.");

        documentsGroup.MapPost("/{id:guid}/review", BeginReview)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("BeginDocumentReview", "Starts or resumes staff review of a document draft.", "Starts document review.");

        documentsGroup.MapPost("/{id:guid}/changes-requested", RequestChanges)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("RequestDocumentChanges", "Records requested changes for a document draft.", "Requests document changes.");

        documentsGroup.MapPost("/{id:guid}/changes-acknowledged", AcknowledgeChanges)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("AcknowledgeDocumentChanges", "Acknowledges the source or template changes of a regenerated document draft so it can be approved.", "Acknowledges document changes.");

        documentsGroup.MapPatch("/{id:guid}/fields/{fieldId}", UpdateField)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>()
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("UpdateDocumentField", "Updates one staff-editable document field.", "Updates a document field.");
    }

    private static void MapLifecycle(RouteGroupBuilder documentsGroup)
    {
        documentsGroup.MapPost("/{id:guid}/approve", Approve)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("ApproveDocument", "Approves a document draft for finalization.", "Approves a document.");

        documentsGroup.MapPost("/{id:guid}/finalize", FinalizeDocument)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("FinalizeDocument", "Finalizes and seals a document artifact.", "Finalizes a document.");

        documentsGroup.MapPost("/{id:guid}/regenerate", Regenerate)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>()
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithAdminMetadata("RegenerateDocument", "Creates a replacement document revision from current source data.", "Regenerates a document.");

        documentsGroup.MapPost("/{id:guid}/void", Void)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<GetDocumentDto>()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("VoidDocument", "Voids a document using the server-defined administrative reason code.", "Voids a document.");

        documentsGroup.MapGet("/{id:guid}/download", DownloadFinalizedArtifact)
            .RequireAuthorization(AdminAuthorization.DocumentManage)
            .Produces<Stream>(StatusCodes.Status200OK, contentType: "text/html")
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("DownloadDocumentArtifact", "Downloads a finalized document artifact through a mediated response.", "Downloads a document artifact.");
    }

    [ObserveDocumentOperation(DocumentOperation.Generate)]
    private static async Task<IResult> GenerateContractDraft(
        [FromRoute] Guid bookingId,
        [FromQuery] string? locale,
        [Required, FromHeader(Name = IdempotencyKeyHeader.Name)] string? idempotencyKeyHeader,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var keyResult = IdempotencyKeyHeader.Create(idempotencyKeyHeader);
        if (keyResult.IsFailure)
        {
            return ToError(keyResult.ConvertError());
        }

        var auditContext = CreateAuditContext(httpContext);
        var result = await ExecuteDocumentCommand(() => sender.Send(
            new GenerateContractDraftCommand(
                bookingId,
                auditContext,
                keyResult.Value)
            {
                Locale = locale,
            },
            ct).AsTask(),
            new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.Generate, null, bookingId),
            scopeFactory,
            ct);
        if (result.IsFailure)
        {
            return ToError(result.ConvertError());
        }

        var document = await queryService.GetById(result.Value, ct);
        return document is null
            ? ToError(DocumentErrors.DocumentNotFound())
            : TypedResults.Created($"/api/v1/documents/{document.Id}", document);
    }

    [ObserveDocumentOperation(DocumentOperation.Generate)]
    private static async Task<IResult> GeneratePartnerBriefing(
        [FromRoute] Guid bookingId,
        [FromQuery] string? locale,
        [Required, FromHeader(Name = IdempotencyKeyHeader.Name)] string? idempotencyKeyHeader,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var keyResult = IdempotencyKeyHeader.Create(idempotencyKeyHeader);
        if (keyResult.IsFailure)
        {
            return ToError(keyResult.ConvertError());
        }

        var auditContext = CreateAuditContext(httpContext);
        var result = await ExecuteDocumentCommand(
            () => sender.Send(new GeneratePartnerBriefingCommand(bookingId, auditContext, keyResult.Value) { Locale = locale }, ct).AsTask(),
            new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.Generate, null, bookingId),
            scopeFactory,
            ct);
        return await CreatedDocument(result, queryService, ct);
    }

    [ObserveDocumentOperation(DocumentOperation.Generate)]
    private static async Task<IResult> GenerateTourPresentation(
        [FromRoute] Guid tourId,
        [FromQuery] string? locale,
        [Required, FromHeader(Name = IdempotencyKeyHeader.Name)] string? idempotencyKeyHeader,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var keyResult = IdempotencyKeyHeader.Create(idempotencyKeyHeader);
        if (keyResult.IsFailure)
        {
            return ToError(keyResult.ConvertError());
        }

        var auditContext = CreateAuditContext(httpContext);
        var result = await ExecuteDocumentCommand(
            () => sender.Send(new GenerateTourPresentationCommand(tourId, auditContext, keyResult.Value) { Locale = locale }, ct).AsTask(),
            new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.Generate, null, null, tourId),
            scopeFactory,
            ct);
        return await CreatedDocument(result, queryService, ct);
    }

    private static async Task<IResult> CreatedDocument(Result<Guid> result, IDocumentQueryService queryService, CancellationToken ct)
    {
        if (result.IsFailure)
        {
            return ToError(result.ConvertError());
        }

        var document = await queryService.GetById(result.Value, ct);
        return document is null
            ? ToError(DocumentErrors.DocumentNotFound())
            : TypedResults.Created($"/api/v1/documents/{document.Id}", document);
    }

    private static async Task<IResult> ListDocumentsOfBooking(
        [FromRoute] Guid bookingId,
        [FromServices] IDocumentQueryService queryService,
        CancellationToken ct) =>
        TypedResults.Ok(await queryService.ListForBooking(bookingId, ct));

    [ObserveDocumentOperation(DocumentOperation.Preview)]
    private static async Task<IResult> GetDocumentById(
        [FromRoute] Guid id,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] DocumentAuditWriter documentAuditWriter,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var auditContext = CreateAuditContext(httpContext);
        var document = await queryService.GetById(id, ct);
        if (document is null)
        {
            var auditResult = await documentAuditWriter.Add(
                auditContext,
                DocumentAuditOperation.Read,
                id,
                null,
                null,
                DocumentAuditOutcome.Rejected,
                DocumentAuditReasonCode.DocumentNotFound,
                ct);
            return ToError(Audited(httpContext.RequestServices, DocumentAuditOperation.Read, auditResult, DocumentErrors.DocumentNotFound()));
        }

        var successfulAudit = await documentAuditWriter.Add(
            auditContext,
            DocumentAuditOperation.Read,
            document.Id,
            document.BookingId,
            document.TourId,
            document.Revision,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            ct);
        var recorded = Audited(httpContext.RequestServices, DocumentAuditOperation.Read, successfulAudit, Result.Ok());
        return recorded.IsFailure ? ToError(recorded) : TypedResults.Ok(document);
    }

    [ObserveDocumentOperation(DocumentOperation.Review)]
    private static async Task<IResult> BeginReview(
        [FromRoute] Guid id,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var auditContext = CreateAuditContext(httpContext);
        return await GetDocumentAfterCommand(
            await ExecuteDocumentCommand(
                () => sender.Send(new BeginDocumentReviewCommand(id, auditContext), ct).AsTask(),
                new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.BeginReview, id, null),
                scopeFactory,
                ct),
            id,
            queryService,
            ct);
    }

    [ObserveDocumentOperation(DocumentOperation.RequestChanges)]
    private static async Task<IResult> RequestChanges(
        [FromRoute] Guid id,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var auditContext = CreateAuditContext(httpContext);
        return await GetDocumentAfterCommand(
            await ExecuteDocumentCommand(
                () => sender.Send(new RequestDocumentChangesCommand(id, auditContext), ct).AsTask(),
                new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.RequestChanges, id, null),
                scopeFactory,
                ct),
            id,
            queryService,
            ct);
    }

    [ObserveDocumentOperation(DocumentOperation.AcknowledgeChanges)]
    private static async Task<IResult> AcknowledgeChanges(
        [FromRoute] Guid id,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var auditContext = CreateAuditContext(httpContext);
        return await GetDocumentAfterCommand(
            await ExecuteDocumentCommand(
                () => sender.Send(new AcknowledgeDocumentChangesCommand(id, auditContext), ct).AsTask(),
                new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.AcknowledgeChanges, id, null),
                scopeFactory,
                ct),
            id,
            queryService,
            ct);
    }

    [ObserveDocumentOperation(DocumentOperation.UpdateField)]
    private static async Task<IResult> UpdateField(
        [FromRoute] Guid id,
        [FromRoute] string fieldId,
        [FromBody] UpdateDocumentFieldDto dto,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var auditContext = CreateAuditContext(httpContext);

        return await GetDocumentAfterCommand(
            await ExecuteDocumentCommand(
                () => sender.Send(new UpdateDocumentFieldCommand(id, fieldId, dto.Value, auditContext), ct).AsTask(),
                new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.UpdateField, id, null),
                scopeFactory,
                ct),
            id,
            queryService,
            ct);
    }

    [ObserveDocumentOperation(DocumentOperation.Approve)]
    private static async Task<IResult> Approve(
        [FromRoute] Guid id,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var auditContext = CreateAuditContext(httpContext);
        return await GetDocumentAfterCommand(
            await ExecuteDocumentCommand(
                () => sender.Send(new ApproveDocumentCommand(id, auditContext), ct).AsTask(),
                new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.Approve, id, null),
                scopeFactory,
                ct),
            id,
            queryService,
            ct);
    }

    [ObserveDocumentOperation(DocumentOperation.Finalize)]
    private static async Task<IResult> FinalizeDocument(
        [FromRoute] Guid id,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var auditContext = CreateAuditContext(httpContext);
        return await GetDocumentAfterCommand(
            await ExecuteDocumentCommand(
                () => sender.Send(new FinalizeDocumentCommand(id, auditContext), ct).AsTask(),
                new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.Finalize, id, null),
                scopeFactory,
                ct),
            id,
            queryService,
            ct);
    }

    [ObserveDocumentOperation(DocumentOperation.Regenerate)]
    private static async Task<IResult> Regenerate(
        [FromRoute] Guid id,
        [Required, FromHeader(Name = IdempotencyKeyHeader.Name)] string? idempotencyKeyHeader,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var keyResult = IdempotencyKeyHeader.Create(idempotencyKeyHeader);
        if (keyResult.IsFailure)
        {
            return ToError(keyResult.ConvertError());
        }

        var auditContext = CreateAuditContext(httpContext);
        var result = await ExecuteDocumentCommand(() => sender.Send(
            new RegenerateDocumentDraftCommand(id, auditContext, keyResult.Value),
            ct).AsTask(),
            new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.Regenerate, id, null),
            scopeFactory,
            ct);
        if (result.IsFailure)
        {
            return ToError(result.ConvertError());
        }

        var document = await queryService.GetById(result.Value, ct);
        return document is null ? ToError(DocumentErrors.DocumentNotFound()) : TypedResults.Ok(document);
    }

    [ObserveDocumentOperation(DocumentOperation.Void)]
    private static async Task<IResult> Void(
        [FromRoute] Guid id,
        [FromServices] ISender sender,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] IServiceScopeFactory scopeFactory,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var auditContext = CreateAuditContext(httpContext);
        return await GetDocumentAfterCommand(
            await ExecuteDocumentCommand(
                () => sender.Send(new VoidDocumentCommand(id, DocumentVoidReason.AdministrativeVoid, auditContext), ct).AsTask(),
                new DocumentCommandAuditMetadata(auditContext, DocumentAuditOperation.Void, id, null),
                scopeFactory,
                ct),
            id,
            queryService,
            ct);
    }

    [ObserveDocumentOperation(DocumentOperation.Download)]
    private static async Task<IResult> DownloadFinalizedArtifact(
        [FromRoute] Guid id,
        [FromServices] GetFinalizedDocumentArtifactHandler handler,
        [FromServices] IDocumentQueryService queryService,
        [FromServices] DocumentAuditWriter documentAuditWriter,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var auditContext = CreateAuditContext(httpContext);
        var result = await handler.Handle(new GetFinalizedDocumentArtifactQuery(id, auditContext.ActorId), ct);
        if (result.IsFailure)
        {
            var failure = result.ConvertError();
            var metadata = await queryService.GetAuditMetadataById(id, ct);
            var auditResult = await documentAuditWriter.Add(
                auditContext,
                DocumentAuditOperation.Download,
                id,
                metadata?.BookingId,
                metadata?.TourId,
                metadata?.Revision,
                DocumentAuditOutcome.Rejected,
                GetDownloadRefusalReasonCode(failure),
                ct);
            return ToError(Audited(httpContext.RequestServices, DocumentAuditOperation.Download, auditResult, failure));
        }

        var artifact = result.Value;
        var successfulAudit = await documentAuditWriter.Add(
            auditContext,
            DocumentAuditOperation.Download,
            artifact.DocumentId,
            artifact.BookingId,
            artifact.TourId,
            artifact.Revision,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            ct);
        var recorded = Audited(httpContext.RequestServices, DocumentAuditOperation.Download, successfulAudit, Result.Ok());
        if (recorded.IsFailure)
        {
            return ToError(recorded);
        }

        httpContext.Response.Headers.CacheControl = "no-store";
        httpContext.Response.Headers.Pragma = "no-cache";
        httpContext.Response.Headers.Expires = "0";
        httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
        httpContext.Response.Headers.ContentSecurityPolicy = DocumentArtifactDelivery.ContentSecurityPolicy;
        return TypedResults.Bytes(artifact.Content, DocumentArtifactResponse.ContentType, artifact.FileName, enableRangeProcessing: false);
    }

    private static async Task<IResult> GetDocumentAfterCommand(
        Result result,
        Guid documentId,
        IDocumentQueryService queryService,
        CancellationToken ct)
    {
        if (result.IsFailure)
        {
            return ToError(result);
        }

        var document = await queryService.GetById(documentId, ct);
        return document is null ? ToError(DocumentErrors.DocumentNotFound()) : TypedResults.Ok(document);
    }

    private sealed record DocumentCommandAuditMetadata(
        DocumentAuditContext Context,
        DocumentAuditOperation Operation,
        Guid? DocumentId,
        Guid? BookingId,
        Guid? TourId = null);

    private static async Task<Result> ExecuteDocumentCommand(
        Func<Task<Result>> operation,
        DocumentCommandAuditMetadata auditMetadata,
        IServiceScopeFactory scopeFactory,
        CancellationToken ct)
    {
        try
        {
            var result = await operation();
            if (result.ErrorDetails?.Code != ResultErrorCodes.ConcurrencyConflict)
            {
                return result;
            }

            var auditResult = await RecordRejectedConcurrencyAudit(scopeFactory, auditMetadata, ct);
            return auditResult.IsFailure ? auditResult : result;
        }
        catch (DocumentRevisionConflictException)
        {
            var auditResult = await RecordRejectedConcurrencyAudit(scopeFactory, auditMetadata, ct);
            return auditResult.IsFailure ? auditResult : DocumentErrors.DocumentRevisionAlreadyExists();
        }
        catch (DocumentBookingEligibilityConflictException)
        {
            var auditResult = await RecordRejectedConcurrencyAudit(scopeFactory, auditMetadata, ct);
            return auditResult.IsFailure ? auditResult : DocumentErrors.BookingIsNotAccepted();
        }
    }

    private static async Task<Result<T>> ExecuteDocumentCommand<T>(
        Func<Task<Result<T>>> operation,
        DocumentCommandAuditMetadata auditMetadata,
        IServiceScopeFactory scopeFactory,
        CancellationToken ct)
        where T : notnull
    {
        try
        {
            var result = await operation();
            if (result.ErrorDetails?.Code != ResultErrorCodes.ConcurrencyConflict)
            {
                return result;
            }

            var auditResult = await RecordRejectedConcurrencyAudit(scopeFactory, auditMetadata, ct);
            return auditResult.IsFailure ? auditResult.ConvertError<T>() : result;
        }
        catch (DocumentRevisionConflictException)
        {
            var auditResult = await RecordRejectedConcurrencyAudit(scopeFactory, auditMetadata, ct);
            return auditResult.IsFailure
                ? auditResult.ConvertError<T>()
                : DocumentErrors.DocumentRevisionAlreadyExists().ConvertError<T>();
        }
        catch (DocumentBookingEligibilityConflictException)
        {
            var auditResult = await RecordRejectedConcurrencyAudit(scopeFactory, auditMetadata, ct);
            return auditResult.IsFailure
                ? auditResult.ConvertError<T>()
                : DocumentErrors.BookingIsNotAccepted().ConvertError<T>();
        }
    }

    private static async Task<Result> RecordRejectedConcurrencyAudit(
        IServiceScopeFactory scopeFactory,
        DocumentCommandAuditMetadata metadata,
        CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var serviceProvider = scope.ServiceProvider;
        var documentAuditWriter = serviceProvider.GetRequiredService<DocumentAuditWriter>();
        var bookingId = metadata.BookingId;
        Guid? tourId = null;
        int? revision = null;

        if (metadata.DocumentId is { } documentId)
        {
            var queryService = serviceProvider.GetRequiredService<IDocumentQueryService>();
            var document = await queryService.GetAuditMetadataById(documentId, ct);
            if (document is not null)
            {
                bookingId = document.BookingId;
                tourId = document.TourId;
                revision = document.Revision;
            }
        }

        var auditResult = await documentAuditWriter.Add(
            metadata.Context,
            metadata.Operation,
            metadata.DocumentId,
            bookingId,
            tourId ?? metadata.TourId,
            revision,
            DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.StateConflict,
            ct);
        return Audited(serviceProvider, metadata.Operation, auditResult, auditResult);
    }

    /// <summary>
    /// Returns the outcome of an audited operation, or a server-side failure when its audit record could not be written.
    /// The caller sent nothing wrong then, so the evidence problem is logged and never returned as a validation error.
    /// </summary>
    internal static Result Audited(IServiceProvider services, DocumentAuditOperation operation, Result audit, Result outcome)
    {
        if (!audit.TryGetError(out var error))
        {
            return outcome;
        }

        services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DocumentEndpoints)).DocumentAuditNotRecorded(operation, error.Detail);
        return DocumentAuditErrors.AuditStoreUnavailable();
    }

    /// <summary>Creates the trusted audit context with the request's server-generated correlation identifier.</summary>
    internal static DocumentAuditContext CreateAuditContext(HttpContext httpContext)
    {
        var actorId = httpContext.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            throw new InvalidOperationException("Document operations require an authenticated subject identifier.");
        }

        var auditContextResult = DocumentAuditContext.Create(actorId, DocumentEndpointTelemetry.GetCorrelationId(httpContext).ToString("N"));
        if (auditContextResult.IsFailure)
        {
            throw new InvalidOperationException("Document operations require valid audit metadata.");
        }

        return auditContextResult.Value;
    }

    /// <summary>Names a refused download with one of the two reasons a rejected download audit accepts.</summary>
    private static DocumentAuditReasonCode GetDownloadRefusalReasonCode(Result result) => result.Status switch
    {
        ResultStatus.NotFound => DocumentAuditReasonCode.DocumentNotFound,
        _ => DocumentAuditReasonCode.ArtifactUnavailable
    };

    private static IResult ToError(Result result) => result.Status switch
    {
        ResultStatus.NotFound => result.ToNotFound(),
        ResultStatus.Conflict => result.ToConflict(),
        ResultStatus.Invalid => result.ToValidationProblem(),
        ResultStatus.Unavailable => TypedResults.Problem(result.ErrorDetails?.Detail, statusCode: StatusCodes.Status503ServiceUnavailable),
        _ => TypedResults.Problem("The document operation could not be completed.", statusCode: StatusCodes.Status500InternalServerError)
    };
}
