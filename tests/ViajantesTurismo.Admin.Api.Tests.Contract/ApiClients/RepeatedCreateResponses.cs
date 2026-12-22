using System.Net;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>Builds clients of an Admin API that answers every write with a coded conflict.</summary>
internal static class RepeatedCreateResponses
{
    /// <summary>The hold as it is after its release.</summary>
    public const string ReleasedHold = """ "releasedBy":"actor-2","releasedAt":"2026-10-02T09:00:00Z","releaseReasonCode":"CLAIM-CLOSED","isRestraining":false """;

    /// <summary>The hold while its release waits for another staff member.</summary>
    public const string PendingHold = """ "isRestraining":true,"pendingRelease":{"proposedBy":"actor-2","proposedAt":"2026-10-02T09:00:00Z","reasonCode":"CLAIM-CLOSED","activeStaffCount":2} """;

    /// <summary>The hold after its release request was withdrawn.</summary>
    public const string WithdrawnHold = """ "isRestraining":true """;

    /// <summary>The identifier of the hold that <see cref="Holds" /> returns.</summary>
    public static Guid HoldId { get; } = Guid.Parse("33333333-3333-3333-3333-333333333333");

    /// <summary>Answers the hold list with another hold and the hold in the given state.</summary>
    public static HttpResponseMessage Holds(string state) =>
        ContractHttpClientTestHelper.JsonResponse($"[{Hold(Guid.CreateVersion7(), WithdrawnHold)},{Hold(HoldId, state)}]", HttpStatusCode.OK);

    /// <summary>Returns a valid request for a hold with the identifier.</summary>
    public static CreateDocumentHoldDto Placement(Guid id) => new()
    {
        Id = id,
        Basis = ContractConstants.DocumentHoldBasisLegalClaim,
        PurposeCode = "PURPOSE-1",
        AuthorityReference = "AUTH-1",
        ReviewDueAt = new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero)
    };

    /// <summary>Starts a client whose create or release answers "already created" and whose hold list shows the hold in a state.</summary>
    /// <param name="hold">The state of the hold in the list, for example <see cref="WithdrawnHold" />.</param>
    /// <returns>The client.</returns>
    public static HttpClient CreateClientAfterRepeat(string hold) =>
        CreateClient(ApiProblemCodes.AlreadyCreated, () => Holds(hold));

    /// <summary>Builds a release request for any hold.</summary>
    /// <returns>The request.</returns>
    public static ReleaseDocumentHoldDto Release() => new() { Id = Guid.CreateVersion7(), ReasonCode = "CLAIM-CLOSED" };

    /// <summary>Answers writes with a conflict that carries the code, and reads with the given response.</summary>
    /// <param name="code">The code of the conflict.</param>
    /// <param name="read">Answers a read; null when the client must not read.</param>
    public static HttpClient CreateClient(string code, Func<HttpResponseMessage>? read = null) =>
        ContractHttpClientTestHelper.CreateClient(request =>
        {
            if (request.Method == HttpMethod.Get)
            {
                return (read ?? throw new InvalidOperationException("Unexpected read."))();
            }

            return ContractHttpClientTestHelper.JsonResponse($$"""{"{{ApiProblemCodes.ExtensionName}}":"{{code}}"}""", HttpStatusCode.Conflict);
        });

    private static string Hold(Guid id, string state) => $$"""
        {
          "id":"{{id}}",
          "basis":"LegalClaim",
          "purposeCode":"PURPOSE-1",
          "authorityReference":"AUTH-1",
          "placedBy":"actor-1",
          "placedAt":"2026-10-01T09:00:00Z",
          "effectiveFrom":"2026-10-01T09:00:00Z",
          "reviewDueAt":"2027-01-01T09:00:00Z",
          {{state}}
        }
        """;
}
