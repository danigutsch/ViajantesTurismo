using Microsoft.AspNetCore.Http.HttpResults;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.Application;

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
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPut(CreditRoute, RecordPhotoCredit)
            .WithName(nameof(RecordPhotoCredit))
            .WithSummary("Records or revises a photo credit. The credit stays private until approved and published.")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPost(CreditRoute + "/approve", ApprovePhotoCredit)
            .WithName(nameof(ApprovePhotoCredit))
            .WithSummary("Approves a photo's recorded credit.")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPost(CreditRoute + "/publish", PublishPhotoCredit)
            .WithName(nameof(PublishPhotoCredit))
            .WithSummary("Publishes a photo's approved credit in the public Gallery.")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPost(CreditRoute + "/withdraw", WithdrawPhotoCredit)
            .WithName(nameof(WithdrawPhotoCredit))
            .WithSummary("Withdraws a photo credit from public output and keeps its audit history.")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
    }

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound>> GetPhotoCredit(
        Guid id, PhotoCreditReviewService credits, CancellationToken ct)
    {
        var review = await credits.Get(id, ct).ConfigureAwait(false);
        return review.IsSuccess ? TypedResults.Ok(PhotoCreditContract.ToReviewDto(review.Value)) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> RecordPhotoCredit(
        Guid id, CatalogPhotoCreditDto credit, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct)
    {
        if (context.User.GetSubjectId() is not { Length: > 0 } actorId)
        {
            return TypedResults.Unauthorized();
        }

        var fields = PhotoCreditContract.ToFields(credit);
        if (fields.IsFailure)
        {
            return fields.ToValidationProblem();
        }

        return ToResponse(await credits.Record(id, fields.Value, actorId, ct).ConfigureAwait(false));
    }

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> ApprovePhotoCredit(
        Guid id, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct) =>
        await Transition(context, actorId => credits.Approve(id, actorId, ct));

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> PublishPhotoCredit(
        Guid id, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct) =>
        await Transition(context, actorId => credits.Publish(id, actorId, ct));

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> WithdrawPhotoCredit(
        Guid id, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct) =>
        await Transition(context, actorId => credits.Withdraw(id, actorId, ct));

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> Transition(
        HttpContext context, Func<string, Task<Result<PhotoCreditReview>>> change)
    {
        if (context.User.GetSubjectId() is not { Length: > 0 } actorId)
        {
            return TypedResults.Unauthorized();
        }

        return ToResponse(await change(actorId).ConfigureAwait(false));
    }

    private static Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult> ToResponse(
        Result<PhotoCreditReview> result) => result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PhotoCreditContract.ToReviewDto(result.Value)),
            ResultStatus.NotFound => TypedResults.NotFound(),
            ResultStatus.Conflict => result.ToProblem(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => throw new InvalidOperationException($"Unexpected photo credit result status {result.Status}."),
        };
}
