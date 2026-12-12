using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

/// <summary>Covers how staff, privacy and operations endpoints answer handler outcomes, including ones no handler should produce.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class AdminOperationOutcomeTests
{
    [Theory]
    [InlineData("POST", "/api/v1/staff/initial-member", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/staff/initial-member", ResultStatus.Conflict, HttpStatusCode.Conflict)]
    [InlineData("POST", "/api/v1/staff", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/staff/{id}/deactivate", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/staff/{id}/deactivate", ResultStatus.Invalid, HttpStatusCode.BadRequest)]
    [InlineData("POST", "/api/v1/privacy/subject-requests", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/privacy/subject-requests/{id}/access-export", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/privacy/subject-requests/{id}/erasure", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/privacy/subject-requests/{id}/erasure", ResultStatus.Invalid, HttpStatusCode.BadRequest)]
    [InlineData("POST", "/api/v1/operations/disposition-history/watermarks", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/operations/document-maintenance/drafts/trigger", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/operations/document-maintenance/drafts/trigger", ResultStatus.NotFound, HttpStatusCode.NotFound)]
    [InlineData("POST", "/api/v1/operations/branding-recovery/begin", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/operations/branding-recovery/reseed-authorization", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/operations/messaging/outbox/{id}/body", ResultStatus.Forbidden, HttpStatusCode.InternalServerError)]
    [InlineData("POST", "/api/v1/operations/messaging/outbox/{id}/body", ResultStatus.NotFound, HttpStatusCode.NotFound)]
    public async Task An_operation_answers_the_handler_outcome_and_fails_on_one_it_does_not_expect(
        string method, string template, ResultStatus outcome, HttpStatusCode expectedStatus)
    {
        // Arrange
        var sender = new FixedOutcomeSender(outcome);
        await using var factory = OutcomeTestHost.Create(sender);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = ActorRequestCase.Create(method, template, Guid.CreateVersion7());
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        sender.Requests.ShouldHaveSingleItem();
        var disclosesHandlerDetail = body.Contains(FixedOutcomeResults.Detail, StringComparison.Ordinal);
        disclosesHandlerDetail.ShouldBe(expectedStatus is HttpStatusCode.BadRequest or HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("/api/v1/operations/messaging/outbox/{id}/body")]
    [InlineData("/api/v1/operations/messaging/events/{id}/export")]
    public async Task An_accepted_messaging_control_that_returns_no_value_is_a_server_error(string template)
    {
        // Arrange
        var sender = new ScriptedSender(_ => Result.Ok(MessagingControlResult.Completed));
        await using var factory = OutcomeTestHost.Create(sender);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = ActorRequestCase.Create("POST", template, Guid.CreateVersion7());

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        sender.Requests.ShouldHaveSingleItem().ShouldBeOfType<ApplyMessagingControlCommand>();
    }
}
