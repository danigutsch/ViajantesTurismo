using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Api.Tests.Api.Staff;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class DocumentHoldReleaseWithdrawalEndpointTests
{
    [Fact]
    public async Task The_requester_withdraws_a_pending_release_and_the_hold_stays_in_effect()
    {
        // Arrange
        var audits = new CapturingDocumentAuditStore();
        await using var api = DocumentHoldScenario.Create(audits: audits, staff: StaffDirectoryStates.TwoActiveAdmins());
        var ct = TestContext.Current.CancellationToken;
        var holdId = await api.PlaceHold(ct);
        await api.RequestRelease(holdId, ct);
        var withdrawUri = api.HoldRoute(holdId, "release/withdraw");

        // Act
        using var withdrawal = await api.Client.PostAsync(withdrawUri, null, ct);
        var kept = await withdrawal.Content.ReadFromJsonAsync<GetDocumentHoldDto>(ct);
        using var second = await api.Client.PostAsync(withdrawUri, null, ct);

        // Assert
        withdrawal.StatusCode.ShouldBe(HttpStatusCode.OK);
        var read = kept.ShouldNotBeNull();
        read.PendingRelease.ShouldBeNull();
        read.ReleasedAt.ShouldBeNull();
        read.IsRestraining.ShouldBeTrue();
        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        api.Holds.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
        var operations = audits.Records.Select(record => (record.Operation, record.Outcome, record.ReasonCode)).ToArray();
        operations.ShouldBe(
        [
            (DocumentAuditOperation.PlaceHold, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldPlacement),
            (DocumentAuditOperation.ProposeHoldRelease, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldReleaseProposal),
            (DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldReleaseWithdrawal),
        ]);
    }

    [Theory]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Reader", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_the_hold_permission_may_withdraw_a_release(string? role, HttpStatusCode expected)
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create(role);

        // Act
        using var response = await api.Client.PostAsync(api.HoldRoute(Guid.CreateVersion7(), "release/withdraw"), null, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected);
    }
}
