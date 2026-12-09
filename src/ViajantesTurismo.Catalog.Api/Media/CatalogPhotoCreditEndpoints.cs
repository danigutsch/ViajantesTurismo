using Microsoft.AspNetCore.Http.HttpResults;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.Application;
using static ViajantesTurismo.Catalog.Api.CatalogValidationProblems;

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
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPost(CreditRoute + "/approve", ApprovePhotoCredit)
            .WithName(nameof(ApprovePhotoCredit))
            .WithSummary("Approves a photo's recorded credit.")
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPost(CreditRoute + "/publish", PublishPhotoCredit)
            .WithName(nameof(PublishPhotoCredit))
            .WithSummary("Publishes a photo's approved credit in the public Gallery.")
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
        managementCatalog.MapPost(CreditRoute + "/withdraw", WithdrawPhotoCredit)
            .WithName(nameof(WithdrawPhotoCredit))
            .WithSummary("Withdraws a photo credit from public output and keeps its audit history.")
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.PhotoRights);
    }

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound>> GetPhotoCredit(
        Guid id, PhotoCreditReviewService credits, CancellationToken ct)
    {
        var review = await credits.Get(id, ct).ConfigureAwait(false);
        return review.IsSuccess ? TypedResults.Ok(PhotoCreditContract.ToReviewDto(review.Value)) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, Conflict, UnauthorizedHttpResult>> RecordPhotoCredit(
        Guid id, CatalogPhotoCreditDto credit, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct)
    {
        if (context.User.GetSubjectId() is not { Length: > 0 } actorId)
        {
            return TypedResults.Unauthorized();
        }

        var fields = PhotoCreditContract.ToFields(credit);
        if (fields.IsFailure)
        {
            return ToValidationProblem(fields.ErrorDetails ?? throw new InvalidOperationException("Invalid credit fields must include validation details."));
        }

        return ToResponse(await credits.Record(id, fields.Value, actorId, ct).ConfigureAwait(false));
    }

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, Conflict, UnauthorizedHttpResult>> ApprovePhotoCredit(
        Guid id, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct) =>
        await Transition(context, actorId => credits.Approve(id, actorId, ct));

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, Conflict, UnauthorizedHttpResult>> PublishPhotoCredit(
        Guid id, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct) =>
        await Transition(context, actorId => credits.Publish(id, actorId, ct));

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, Conflict, UnauthorizedHttpResult>> WithdrawPhotoCredit(
        Guid id, PhotoCreditReviewService credits, HttpContext context, CancellationToken ct) =>
        await Transition(context, actorId => credits.Withdraw(id, actorId, ct));

    private static async Task<Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, Conflict, UnauthorizedHttpResult>> Transition(
        HttpContext context, Func<string, Task<Result<PhotoCreditReview>>> change)
    {
        if (context.User.GetSubjectId() is not { Length: > 0 } actorId)
        {
            return TypedResults.Unauthorized();
        }

        return ToResponse(await change(actorId).ConfigureAwait(false));
    }

    private static Results<Ok<CatalogPhotoCreditReviewDto>, NotFound, ValidationProblem, Conflict, UnauthorizedHttpResult> ToResponse(
        Result<PhotoCreditReview> result) => result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PhotoCreditContract.ToReviewDto(result.Value)),
            ResultStatus.NotFound => TypedResults.NotFound(),
            ResultStatus.Conflict => TypedResults.Conflict(),
            ResultStatus.Invalid => ToValidationProblem(result.ErrorDetails ?? throw new InvalidOperationException("Invalid credits must include validation details.")),
            _ => throw new InvalidOperationException($"Unexpected photo credit result status {result.Status}."),
        };
}
