using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.OpenApi;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Resources;
using ViajantesTurismo.ServiceDefaults;

namespace ViajantesTurismo.Catalog.Api.Media;

/// <summary>Maps the administrator workflow that records, approves, publishes and withdraws a photo credit.</summary>
internal static class CatalogPhotoCreditEndpoints
{
    private const string CreditRoute = "/media/images/{id:guid}/credit";

    /// <summary>Registers the photo credit routes on the management Catalog group.</summary>
    internal static void MapCatalogPhotoCreditEndpoints(this IEndpointRouteBuilder managementCatalog)
    {
        managementCatalog.MapGet(CreditRoute, GetPhotoCredit)
            .WithName(nameof(GetPhotoCredit))
            .WithSummary("Gets a photo's recorded credit, review state and audit history.")
            .WithEntityTagResponseHeader()
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPut(CreditRoute, RecordPhotoCredit)
            .WithName(nameof(RecordPhotoCredit))
            .WithSummary("Records or revises a photo credit. The credit stays private until approved and published.")
            .WithEntityTagResponseHeader()
            .WithIfMatchForStoredRecord("The entity tag of the latest read. Required for a recorded credit, and omitted for a new one.")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPost(CreditRoute + "/approve", ApprovePhotoCredit)
            .WithName(nameof(ApprovePhotoCredit))
            .WithSummary("Approves a photo's recorded credit.")
            .WithEntityTagResponseHeader()
            .WithIfMatchPrecondition()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPost(CreditRoute + "/publish", PublishPhotoCredit)
            .WithName(nameof(PublishPhotoCredit))
            .WithSummary("Publishes a photo's approved credit in the public Gallery.")
            .WithEntityTagResponseHeader()
            .WithIfMatchPrecondition()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPost(CreditRoute + "/withdraw", WithdrawPhotoCredit)
            .WithName(nameof(WithdrawPhotoCredit))
            .WithSummary("Withdraws a photo credit from public output and keeps its audit history.")
            .WithEntityTagResponseHeader()
            .WithIfMatchPrecondition()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
    }

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound>> GetPhotoCredit(
        Guid id, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct)
    {
        var review = await credits.Get(id, ct).ConfigureAwait(false);
        return review.IsSuccess ? OkWithEntityTag(review.Value, context) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> RecordPhotoCredit(
        Guid id, CatalogPhotoCreditDto credit, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct)
    {
        if (context.User.GetSubjectId() is not { Length: > 0 } actorId)
        {
            return TypedResults.Unauthorized();
        }

        if (!RecordEntityTags.TryReadOptionalIfMatch(context.Request, out var isExpectedVersion, out var problem))
        {
            return problem;
        }

        var fields = PhotoCreditContract.ToFields(credit);
        if (fields.IsFailure)
        {
            return fields.ToValidationProblem();
        }

        return ToResponse(await credits.Record(id, fields.Value, isExpectedVersion, actorId, ct).ConfigureAwait(false), context);
    }

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> ApprovePhotoCredit(
        Guid id, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct) =>
        await Transition(context, (isExpectedVersion, actorId) => credits.Approve(id, isExpectedVersion, actorId, ct));

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> PublishPhotoCredit(
        Guid id, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct) =>
        await Transition(context, (isExpectedVersion, actorId) => credits.Publish(id, isExpectedVersion, actorId, ct));

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> WithdrawPhotoCredit(
        Guid id, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct) =>
        await Transition(context, (isExpectedVersion, actorId) => credits.Withdraw(id, isExpectedVersion, actorId, ct));

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> Transition(
        HttpContext context, Func<Func<long, bool>, string, Task<Result<PhotoCreditReview>>> change)
    {
        if (context.User.GetSubjectId() is not { Length: > 0 } actorId)
        {
            return TypedResults.Unauthorized();
        }

        if (!RecordEntityTags.TryReadIfMatch(context.Request, out var isExpectedVersion, out var problem))
        {
            return problem;
        }

        return ToResponse(await change(isExpectedVersion, actorId).ConfigureAwait(false), context);
    }

    private static Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult> ToResponse(
        Result<PhotoCreditReview> result, HttpContext context) => result.Status switch
        {
            ResultStatus.Ok => OkWithEntityTag(result.Value, context),
            ResultStatus.NotFound => TypedResults.NotFound(),
            ResultStatus.Conflict => ToConflictProblem(result, context.Request),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => throw new InvalidOperationException($"Unexpected photo credit result status {result.Status}."),
        };

    /// <summary>A change that names a version is stale when the credit has another one. A lost first record names none, so it stays a conflict.</summary>
    private static ProblemHttpResult ToConflictProblem(Result<PhotoCreditReview> result, HttpRequest request) => result.ErrorDetails?.Code switch
    {
        ApiProblemCodes.PreconditionRequired => RecordEntityTags.Required(),
        ApiProblemCodes.ConcurrencyConflict when request.Headers.ContainsKey(HeaderNames.IfMatch) => RecordEntityTags.Stale(),
        _ => result.ToProblem()
    };

    private static Ok<CatalogPhotoCreditReviewDto> OkWithEntityTag(PhotoCreditReview review, HttpContext context)
    {
        context.Response.Headers.ETag = RecordEntityTags.Format(review.Credit.Version);
        return TypedResults.Ok(PhotoCreditContract.ToReviewDto(review));
    }
}
