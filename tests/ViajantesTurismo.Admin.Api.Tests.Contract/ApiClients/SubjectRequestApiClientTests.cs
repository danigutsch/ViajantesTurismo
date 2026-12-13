using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class SubjectRequestApiClientTests
{
    private static readonly Guid CaseId = Guid.Parse("0199f0aa-0000-7000-8000-0000000000c1");

    [Fact]
    public async Task List_reads_the_cases_from_the_privacy_route()
    {
        // Arrange
        const string payload = """
            {"items":[{"id":"0199f0aa-0000-7000-8000-0000000000c1","kind":"Erasure","subjectCustomerId":"0199f0aa-0000-7000-8000-0000000000a1",
              "caseReference":"case-1","status":"Completed","receivedAt":"2026-11-27T09:00:00Z","openedBy":"admin-1",
              "openedAt":"2026-11-28T09:00:00Z","exportDeliveryCount":0,"erasureApprovalActiveStaffCount":1,"erasedDraftRevisionCount":2}]}
            """;
        string? path = null;
        using var http = ContractHttpClientTestHelper.CreateClient(request =>
        {
            path = request.RequestUri?.AbsolutePath;
            return ContractHttpClientTestHelper.JsonResponse(payload, HttpStatusCode.OK);
        });
        var client = new SubjectRequestApiClient(http);

        // Act
        var outcome = await client.List(TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        path.ShouldBe("/api/v1/privacy/subject-requests");
        var item = outcome.Value.ShouldNotBeNull().Items.ShouldHaveSingleItem();
        item.Status.ShouldBe("Completed");
        item.ErasedDraftRevisionCount.ShouldBe(2);
    }

    [Fact]
    public async Task Export_reads_the_documents_of_the_delivered_export()
    {
        // Arrange
        const string payload = """
            {"caseId":"0199f0aa-0000-7000-8000-0000000000c1","subjectCustomerId":"0199f0aa-0000-7000-8000-0000000000a1",
             "generatedAt":"2026-11-28T09:00:00Z","documents":[{"documentId":"0199f0aa-0000-7000-8000-0000000000d1",
             "documentLineageId":"0199f0aa-0000-7000-8000-0000000000d2","bookingId":"0199f0aa-0000-7000-8000-0000000000b1",
             "type":"BookingConfirmationContract","status":"Finalized","revision":1,"createdAt":"2026-11-01T00:00:00Z"}],
             "bookings":[{"bookingId":"0199f0aa-0000-7000-8000-0000000000b1","status":"Completed","role":"Principal",
             "notesWithheld":false,"financialRecordsRestricted":true}]}
            """;
        string? request = null;
        using var http = ContractHttpClientTestHelper.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.AbsolutePath}";
            return ContractHttpClientTestHelper.JsonResponse(payload, HttpStatusCode.OK);
        });
        var client = new SubjectRequestApiClient(http);

        // Act
        var outcome = await client.DeliverExport(CaseId, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        request.ShouldBe($"POST /api/v1/privacy/subject-requests/{CaseId:D}/access-export");
        var export = outcome.Value.ShouldNotBeNull();
        export.Documents.ShouldHaveSingleItem().Status.ShouldBe("Finalized");
        export.Bookings.ShouldHaveSingleItem().FinancialRecordsRestricted.ShouldBeTrue();
        export.Customer.ShouldBeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, HttpOutcomeKind.Succeeded)]
    [InlineData(HttpStatusCode.Conflict, HttpOutcomeKind.Conflict)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    public async Task Actions_post_to_their_routes_and_map_the_documented_outcomes(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        List<string?> requests = [];
        using var http = ContractHttpClientTestHelper.CreateClient(message =>
        {
            requests.Add($"{message.Method} {message.RequestUri?.AbsolutePath}");
            return status == HttpStatusCode.NoContent
                ? new HttpResponseMessage(status)
                : ContractHttpClientTestHelper.JsonResponse("""{"detail":"refused"}""", status);
        });
        var client = new SubjectRequestApiClient(http);
        var ct = TestContext.Current.CancellationToken;
        var verify = new VerifySubjectIdentityDto { Method = ContractConstants.SubjectVerificationKnownContactChannel, VerificationReference = "evidence-1" };

        // Act
        HttpOutcomeKind[] outcomes =
        [
            (await client.VerifyIdentity(CaseId, verify, ct)).Kind,
            (await client.Reject(CaseId, new RejectSubjectRequestDto { ReasonCode = "withdrawn" }, ct)).Kind,
            (await client.RequestErasure(CaseId, ct)).Kind,
            (await client.ApproveErasure(CaseId, ct)).Kind,
        ];

        // Assert
        outcomes.Distinct().ShouldHaveSingleItem().ShouldBe(expected);
        requests.ShouldBe(
        [
            $"POST /api/v1/privacy/subject-requests/{CaseId:D}/identity-verification",
            $"POST /api/v1/privacy/subject-requests/{CaseId:D}/rejection",
            $"POST /api/v1/privacy/subject-requests/{CaseId:D}/erasure",
            $"POST /api/v1/privacy/subject-requests/{CaseId:D}/erasure/approval",
        ]);
    }

    [Theory]
    [InlineData(HttpStatusCode.Created, HttpOutcomeKind.Succeeded)]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    public async Task Open_posts_the_case_and_maps_the_outcome(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        string? request = null;
        using var http = ContractHttpClientTestHelper.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.AbsolutePath}";
            return status == HttpStatusCode.Created
                ? new HttpResponseMessage(status)
                : ContractHttpClientTestHelper.JsonResponse("""{"detail":"missing"}""", status);
        });
        var client = new SubjectRequestApiClient(http);
        var input = new CreateSubjectRequestDto
        {
            Id = CaseId,
            Kind = ContractConstants.SubjectRequestKindAccess,
            SubjectCustomerId = Guid.CreateVersion7(),
            CaseReference = "case-1",
            ReceivedAt = new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero),
        };

        // Act
        var outcome = await client.Open(input, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expected);
        request.ShouldBe("POST /api/v1/privacy/subject-requests");
    }
}
