using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

/// <summary>Guards that operations which record an actor refuse a caller whose token names no usable subject.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class AdminSubjectRequirementTests
{
    [Theory]
    [InlineData("POST", "/api/v1/staff/initial-member")]
    [InlineData("POST", "/api/v1/staff")]
    [InlineData("POST", "/api/v1/staff/{id}/deactivate")]
    [InlineData("POST", "/api/v1/privacy/subject-requests")]
    [InlineData("POST", "/api/v1/privacy/subject-requests/{id}/identity-verification")]
    [InlineData("POST", "/api/v1/privacy/subject-requests/{id}/rejection")]
    [InlineData("POST", "/api/v1/privacy/subject-requests/{id}/access-export")]
    [InlineData("POST", "/api/v1/privacy/subject-requests/{id}/erasure")]
    [InlineData("POST", "/api/v1/privacy/subject-requests/{id}/erasure/approval")]
    [InlineData("POST", "/api/v1/operations/disposition-history/watermarks")]
    [InlineData("POST", "/api/v1/operations/document-maintenance/drafts/trigger")]
    [InlineData("POST", "/api/v1/operations/branding-recovery/begin")]
    [InlineData("POST", "/api/v1/operations/branding-recovery/reseed-authorization")]
    [InlineData("POST", "/api/v1/operations/messaging/outbox/{id}/body")]
    [InlineData("POST", "/api/v1/operations/messaging/catalog-delivery/{id}/requeue")]
    [InlineData("DELETE", "/api/v1/tours/{id}?retirementId={id}")]
    public async Task A_caller_without_a_subject_is_unauthorized_and_nothing_is_dispatched(string method, string template)
    {
        // Arrange
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        await using var factory = OutcomeTestHost.Create(sender, rewriteSubject: true, subject: null);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = ActorRequestCase.Create(method, template, Guid.CreateVersion7());

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        sender.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("GET", "/api/v1/documents/{id}", false)]
    [InlineData("POST", "/api/v1/documents/{id}/review", false)]
    [InlineData("POST", "/api/v1/operations/disposition-history/export", false)]
    [InlineData("GET", "/api/v1/documents/{id}", true)]
    [InlineData("POST", "/api/v1/documents/{id}/review", true)]
    public async Task A_document_operation_fails_closed_when_the_caller_cannot_be_named_in_the_audit(string method, string template, bool oversizedSubject)
    {
        // Arrange
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        var subject = oversizedSubject ? new string('s', 4096) : null;
        await using var factory = OutcomeTestHost.Create(sender, rewriteSubject: true, subject);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = ActorRequestCase.Create(method, template, Guid.CreateVersion7());

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        sender.Requests.ShouldBeEmpty();
    }
}
