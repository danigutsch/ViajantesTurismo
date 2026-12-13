using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Operations;

/// <summary>Maps the confirmed, audited and rate-limited messaging controls for one exact event.</summary>
internal static class MessagingControlEndpoints
{
    /// <summary>Registers body loading, terminal delivery requeue and metadata export.</summary>
    /// <param name="app">The Admin API under configuration.</param>
    public static void MapMessagingControlEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var operations = app.MapOperationsGroup(AdminAuthorization.OperationsRead);
        operations.MapPost("/messaging/outbox/{eventId}/body", ReadOutboxBody)
            .RequireAuthorization(AdminAuthorization.OperationsMessagingControl)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("ReadOutboxMessageBody", "Loads the stored body of one Admin outbox message for a confirmed and audited request.",
                "Loads an Admin outbox message body.");
        operations.MapPost("/messaging/catalog-delivery/{eventId}/body", ReadCatalogDeliveryBody)
            .RequireAuthorization(AdminAuthorization.OperationsMessagingControl)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("ReadCatalogDeliveryBody",
                "Loads the stored body of one unfinished Admin-to-Catalog delivery for a confirmed and audited request.",
                "Loads a Catalog delivery body.");
        operations.MapPost("/messaging/catalog-delivery/{eventId}/requeue", RequeueCatalogDelivery)
            .RequireAuthorization(AdminAuthorization.OperationsMessagingControl)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("RequeueCatalogDelivery",
                "Returns one terminal Admin-to-Catalog delivery to ordinary delivery with a fresh attempt budget.",
                "Requeues a terminal Catalog delivery.");
        operations.MapPost("/messaging/events/{eventId}/export", ExportDiagnostics)
            .RequireAuthorization(AdminAuthorization.OperationsMessagingControl)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("ExportMessagingDiagnostics",
                "Assembles the metadata-only outbox and Catalog delivery export for one event, without bodies or stored errors.",
                "Exports messaging diagnostics.");
    }

    private static async Task<Results<Ok<MessagingBodyDto>, UnauthorizedHttpResult, NotFound, ValidationProblem, Conflict<ProblemDetails>>> ReadOutboxBody(
        string eventId, [FromBody] CreateMessagingControlDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct) =>
        await Apply(MessagingControlAction.ReadOutboxBody, eventId, input, sender, context, static value => ToOk(value.Body), ct);

    private static async Task<Results<Ok<MessagingBodyDto>, UnauthorizedHttpResult, NotFound, ValidationProblem, Conflict<ProblemDetails>>> ReadCatalogDeliveryBody(
        string eventId, [FromBody] CreateMessagingControlDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct) =>
        await Apply(MessagingControlAction.ReadCatalogDeliveryBody, eventId, input, sender, context, static value => ToOk(value.Body), ct);

    private static async Task<Results<NoContent, UnauthorizedHttpResult, NotFound, ValidationProblem, Conflict<ProblemDetails>>> RequeueCatalogDelivery(
        string eventId, [FromBody] CreateMessagingControlDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct) =>
        await Apply(MessagingControlAction.RequeueCatalogDelivery, eventId, input, sender, context, static _ => TypedResults.NoContent(), ct);

    private static async Task<Results<Ok<MessagingDiagnosticsExportDto>, UnauthorizedHttpResult, NotFound, ValidationProblem, Conflict<ProblemDetails>>> ExportDiagnostics(
        string eventId, [FromBody] CreateMessagingControlDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct) =>
        await Apply(MessagingControlAction.ExportDiagnostics, eventId, input, sender, context, static value => ToOk(value.Export), ct);

    private static async Task<Results<TSuccess, UnauthorizedHttpResult, NotFound, ValidationProblem, Conflict<ProblemDetails>>> Apply<TSuccess>(
        MessagingControlAction action, string eventId, CreateMessagingControlDto input, ISender sender, HttpContext context,
        Func<MessagingControlResult, TSuccess> success, CancellationToken ct)
        where TSuccess : IResult
    {
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await sender.Send(new ApplyMessagingControlCommand(action, eventId, input, actorId), ct);
        return result.Status switch
        {
            ResultStatus.Ok => success(result.Value),
            ResultStatus.NotFound => TypedResults.NotFound(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected messaging control result."),
        };
    }

    private static Ok<TValue> ToOk<TValue>(TValue? value) where TValue : class =>
        TypedResults.Ok(value ?? throw new InvalidOperationException("The accepted messaging control returned no value."));
}
