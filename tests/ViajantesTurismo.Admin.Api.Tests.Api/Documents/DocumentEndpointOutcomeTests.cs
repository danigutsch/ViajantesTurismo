using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Covers how document endpoints answer once a command completed, was refused, or raced another request.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class DocumentEndpointOutcomeTests
{
    [Theory]
    [InlineData("/api/v1/documents/bookings/{id}/contract-drafts", true, HttpStatusCode.Created)]
    [InlineData("/api/v1/documents/bookings/{id}/contract-drafts", false, HttpStatusCode.NotFound)]
    [InlineData("/api/v1/documents/bookings/{id}/partner-briefings", true, HttpStatusCode.Created)]
    [InlineData("/api/v1/documents/bookings/{id}/partner-briefings", false, HttpStatusCode.NotFound)]
    [InlineData("/api/v1/documents/tours/{id}/presentations", true, HttpStatusCode.Created)]
    [InlineData("/api/v1/documents/tours/{id}/presentations", false, HttpStatusCode.NotFound)]
    [InlineData("/api/v1/documents/{id}/regenerate", true, HttpStatusCode.OK)]
    [InlineData("/api/v1/documents/{id}/regenerate", false, HttpStatusCode.NotFound)]
    public async Task A_generated_revision_is_returned_when_it_can_be_read_and_is_not_found_otherwise(
        string template, bool readable, HttpStatusCode expectedStatus)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(template);
        var document = DocumentOutcomeTestData.Document(Guid.CreateVersion7(), revision: 2);
        var sender = new FixedOutcomeSender(ResultStatus.Ok) { ResultId = readable ? document.Id : Guid.CreateVersion7() };
        await using var factory = DocumentOutcomeTestData.CreateHost(document, sender, new CapturingDocumentAuditStore());
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        var path = template.Replace("{id}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal);
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.PostAsync(new Uri(path, UriKind.Relative), null, ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
        sender.Requests.ShouldHaveSingleItem();
        if (readable)
        {
            var read = await response.Content.ReadFromJsonAsync<GetDocumentDto>(ct);
            read.ShouldNotBeNull().Id.ShouldBe(document.Id);
        }

        if (expectedStatus == HttpStatusCode.Created)
        {
            response.Headers.Location.ShouldBe(new Uri($"/api/v1/documents/{document.Id}", UriKind.Relative));
        }
    }

    [Theory]
    [InlineData("POST", "/review", true)]
    [InlineData("POST", "/review", false)]
    [InlineData("POST", "/changes-requested", true)]
    [InlineData("POST", "/changes-acknowledged", true)]
    [InlineData("PATCH", "/fields/greeting", true)]
    [InlineData("POST", "/approve", true)]
    [InlineData("POST", "/finalize", true)]
    [InlineData("POST", "/void", true)]
    public async Task A_completed_lifecycle_command_returns_the_document_or_reports_it_gone(string method, string suffix, bool readable)
    {
        // Arrange
        var document = DocumentOutcomeTestData.Document(Guid.CreateVersion7(), revision: 2);
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        await using var factory = DocumentOutcomeTestData.CreateHost(document, sender, new CapturingDocumentAuditStore());
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var targetId = readable ? document.Id : Guid.CreateVersion7();
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri($"/api/v1/documents/{targetId}{suffix}", UriKind.Relative));
        if (request.Method == HttpMethod.Patch)
        {
            request.Content = JsonContent.Create(new UpdateDocumentFieldDto { Value = "Updated" });
        }

        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.SendAsync(request, ct);

        // Assert
        response.StatusCode.ShouldBe(readable ? HttpStatusCode.OK : HttpStatusCode.NotFound);
        sender.Requests.ShouldHaveSingleItem();
        if (readable)
        {
            var read = await response.Content.ReadFromJsonAsync<GetDocumentDto>(ct);
            read.ShouldNotBeNull().Id.ShouldBe(document.Id);
        }
    }

    [Theory]
    [InlineData("/api/v1/documents/{id}/review", ResultStatus.Unavailable, HttpStatusCode.ServiceUnavailable, FixedOutcomeResults.Detail)]
    [InlineData("/api/v1/documents/{id}/review", ResultStatus.Forbidden, HttpStatusCode.InternalServerError, "The document operation could not be completed.")]
    [InlineData("/api/v1/documents/bookings/{id}/contract-drafts", ResultStatus.Unavailable, HttpStatusCode.ServiceUnavailable, FixedOutcomeResults.Detail)]
    [InlineData("/api/v1/documents/bookings/{id}/partner-briefings", ResultStatus.Forbidden, HttpStatusCode.InternalServerError, "The document operation could not be completed.")]
    [InlineData("/api/v1/documents/{id}/regenerate", ResultStatus.Unavailable, HttpStatusCode.ServiceUnavailable, FixedOutcomeResults.Detail)]
    [InlineData("/api/v1/documents/{id}/holds/{id}/release/approve", ResultStatus.Forbidden, HttpStatusCode.InternalServerError, "The hold operation could not be completed.")]
    [InlineData("/api/v1/documents/{id}/holds/{id}/release/withdraw", ResultStatus.Conflict, HttpStatusCode.Conflict, FixedOutcomeResults.Detail)]
    public async Task A_refused_document_command_is_reported_as_unavailable_or_as_a_generic_failure(
        string template, ResultStatus outcome, HttpStatusCode expectedStatus, string expectedDetail)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(template);
        var document = DocumentOutcomeTestData.Document(Guid.CreateVersion7(), revision: 2);
        var sender = new FixedOutcomeSender(outcome);
        await using var factory = DocumentOutcomeTestData.CreateHost(document, sender, new CapturingDocumentAuditStore());
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        var path = template.Replace("{id}", document.Id.ToString(), StringComparison.Ordinal);
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.PostAsync(new Uri(path, UriKind.Relative), null, ct);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        problem.ShouldNotBeNull().Detail.ShouldBe(expectedDetail);
        sender.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_document_whose_read_cannot_be_audited_is_not_disclosed()
    {
        // Arrange
        var document = DocumentOutcomeTestData.Document(Guid.CreateVersion7(), revision: 0);
        var auditStore = new CapturingDocumentAuditStore();
        await using var factory = DocumentOutcomeTestData.CreateHost(document, new FixedOutcomeSender(ResultStatus.Ok), auditStore);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/documents/{document.Id}", UriKind.Relative), ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        body.Contains("Document audit persistence is unavailable.", StringComparison.Ordinal).ShouldBeTrue();
        body.Contains("The document revision is invalid.", StringComparison.Ordinal).ShouldBeFalse();
        body.Contains(document.SourceVersion, StringComparison.Ordinal).ShouldBeFalse();
        auditStore.Records.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/review", DocumentAuditOperation.BeginReview, nameof(DbUpdateConcurrencyException))]
    [InlineData("/review", DocumentAuditOperation.BeginReview, nameof(DocumentRevisionConflictException))]
    [InlineData("/review", DocumentAuditOperation.BeginReview, nameof(DocumentBookingEligibilityConflictException))]
    [InlineData("/regenerate", DocumentAuditOperation.Regenerate, nameof(DbUpdateConcurrencyException))]
    [InlineData("/regenerate", DocumentAuditOperation.Regenerate, nameof(DocumentRevisionConflictException))]
    [InlineData("/regenerate", DocumentAuditOperation.Regenerate, nameof(DocumentBookingEligibilityConflictException))]
    public async Task A_command_that_raced_another_request_is_audited_against_the_known_document(
        string suffix, DocumentAuditOperation expectedOperation, string exceptionFamily)
    {
        // Arrange
        var document = DocumentOutcomeTestData.Document(Guid.CreateVersion7(), revision: 3);
        var auditStore = new CapturingDocumentAuditStore();
        var sender = new ScriptedSender(_ => throw DocumentRaceExceptions.Create(exceptionFamily));
        await using var factory = DocumentOutcomeTestData.CreateHost(document, sender, auditStore);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));

        // Act
        using var response = await client.PostAsync(
            new Uri($"/api/v1/documents/{document.Id}{suffix}", UriKind.Relative), null, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var audit = auditStore.Records.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(expectedOperation);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(document.Id);
        audit.BookingId.ShouldBe(document.BookingId);
        audit.DocumentRevision.ShouldBe(3);
    }

    [Theory]
    [InlineData("/review", nameof(DbUpdateConcurrencyException))]
    [InlineData("/review", nameof(DocumentRevisionConflictException))]
    [InlineData("/review", nameof(DocumentBookingEligibilityConflictException))]
    [InlineData("/regenerate", nameof(DbUpdateConcurrencyException))]
    [InlineData("/regenerate", nameof(DocumentRevisionConflictException))]
    [InlineData("/regenerate", nameof(DocumentBookingEligibilityConflictException))]
    public async Task A_raced_command_whose_rejection_cannot_be_audited_is_a_server_side_failure(string suffix, string exceptionFamily)
    {
        // Arrange
        var document = DocumentOutcomeTestData.Document(Guid.CreateVersion7(), revision: 0);
        var auditStore = new CapturingDocumentAuditStore();
        var sender = new ScriptedSender(_ => throw DocumentRaceExceptions.Create(exceptionFamily));
        await using var factory = DocumentOutcomeTestData.CreateHost(document, sender, auditStore);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.PostAsync(new Uri($"/api/v1/documents/{document.Id}{suffix}", UriKind.Relative), null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        body.Contains("Document audit persistence is unavailable.", StringComparison.Ordinal).ShouldBeTrue();
        body.Contains("The document revision is invalid.", StringComparison.Ordinal).ShouldBeFalse();
        auditStore.Records.ShouldBeEmpty();
    }
}
