using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class DocumentHoldReleaseLostRaceEndpointTests
{
    [Theory]
    [InlineData("release", DocumentAuditOperation.ReleaseHold)]
    [InlineData("release/approve", DocumentAuditOperation.ReleaseHold)]
    [InlineData("release/withdraw", DocumentAuditOperation.WithdrawHoldRelease)]
    public async Task A_release_decision_that_lost_a_race_is_a_conflict_with_one_rejected_audit(string action, DocumentAuditOperation expectedOperation)
    {
        // Arrange
        var document = DocumentOutcomeTestData.Document(Guid.CreateVersion7(), revision: 1);
        var holdId = Guid.CreateVersion7();
        var audits = new CapturingDocumentAuditStore();
        var sender = new ScriptedSender(static request => DocumentLostRaces.Answer(request, ResultErrorCodes.ConcurrencyConflict));
        await using var factory = DocumentOutcomeTestData.CreateHost(document, sender, audits);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        var request = new ReleaseDocumentHoldDto { Id = Guid.CreateVersion7(), ReasonCode = "reason.closed" };

        // Act
        using var response = await client.PostAsJsonAsync(
            new Uri($"/api/v1/documents/{document.Id}/holds/{holdId}/{action}", UriKind.Relative), request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        body.Contains(ResultErrorCodes.ConcurrencyConflict, StringComparison.Ordinal).ShouldBeTrue();
        var audit = audits.Records.ShouldHaveSingleItem();
        (audit.Operation, audit.Outcome, audit.ReasonCode).ShouldBe((expectedOperation, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.StateConflict));
        (audit.DocumentId, audit.HoldId).ShouldBe((document.Id, holdId));
    }

    [Fact]
    public async Task A_lost_race_whose_rejection_cannot_be_audited_is_a_server_side_failure()
    {
        // Arrange
        var document = DocumentOutcomeTestData.Document(Guid.CreateVersion7(), revision: 1);
        var audits = new CapturingDocumentAuditStore();
        var sender = new ScriptedSender(static request => DocumentLostRaces.Answer(request, ResultErrorCodes.ConcurrencyConflict));
        await using var factory = DocumentOutcomeTestData.CreateHost(document, sender, audits);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.PostAsync(
            new Uri($"/api/v1/documents/{document.Id}/holds/{Guid.Empty}/release/approve", UriKind.Relative), null, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        audits.Records.ShouldBeEmpty();
    }
}
