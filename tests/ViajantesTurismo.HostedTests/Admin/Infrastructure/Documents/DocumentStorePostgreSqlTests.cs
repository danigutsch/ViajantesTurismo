using SharedKernel.BuildingBlocks;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SharedKernel.Idempotency;
using SharedKernel.Npgsql;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.HostedTests.Admin.Infrastructure.Documents;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentStorePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IAsyncLifetime, IClassFixture<PostgreSqlTestServerFixture>
{
    private PostgreSqlDocumentStoreScenario? scenario;

    private PostgreSqlDocumentStoreScenario Scenario =>
        scenario ?? throw new InvalidOperationException("Test scenario is not initialized.");

    public async ValueTask InitializeAsync()
    {
        scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        var currentScenario = scenario;
        scenario = null;

        if (currentScenario is not null)
        {
            await currentScenario.DisposeAsync();
        }
    }

    [Fact]
    public async Task The_document_schema_rejects_a_missing_branding_source_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var draft = DocumentDraftInfrastructureTestData.CreateDraft(new DateTime(2026, 7, 11, 0, 0, 0, DateTimeKind.Utc));
        await Scenario.Seed(draft);

        // Act
        var clearRevision = () => Scenario.ClearBrandingSourceRevision(draft.Id, ct);

        // Assert
        var rejected = await clearRevision.ShouldThrow<PostgresException>();
        rejected.SqlState.ShouldBe(PostgresErrorCodes.NotNullViolation);
        rejected.ColumnName.ShouldBe("BrandingSourceRevision");
        var documents = await Scenario.GetDocuments(ct);
        var reloaded = documents.ShouldHaveSingleItem();
        reloaded.BrandingSourceRevision.ShouldBe(draft.BrandingSourceRevision);
    }

    [Fact]
    public async Task PurgeExpiredDrafts_deletes_only_expired_unfinalized_documents()
    {
        // Arrange
        var now = new DateTime(2026, 7, 11, 0, 0, 0, DateTimeKind.Utc);
        var expired = DocumentDraftInfrastructureTestData.CreateDraft(now.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        var boundaryExpired = DocumentDraftInfrastructureTestData.CreateDraft(now.AddDays(-DocumentLimits.DraftRetentionDays));
        var future = DocumentDraftInfrastructureTestData.CreateDraft(now.AddDays(-DocumentLimits.DraftRetentionDays).AddMinutes(1));
        var current = DocumentDraftInfrastructureTestData.CreateDraft(now);
        var finalized = DocumentDraftInfrastructureTestData.CreateFinalizedDraft(now.AddYears(-1));
        await Scenario.Seed(expired, boundaryExpired, future, current, finalized);

        // Act
        var removedCount = await Scenario.PurgeExpiredDrafts(now, TestContext.Current.CancellationToken);

        // Assert
        removedCount.ShouldBe(2);
        var remaining = await Scenario.GetDocuments(TestContext.Current.CancellationToken);
        remaining.Select(document => document.Id).ShouldContain(future.Id);
        remaining.Select(document => document.Id).ShouldContain(current.Id);
        remaining.Select(document => document.Id).ShouldContain(finalized.Id);
        remaining.Select(document => document.Id).ShouldNotContain(expired.Id);
        remaining.Select(document => document.Id).ShouldNotContain(boundaryExpired.Id);
        var retainedFinalized = remaining.ShouldHaveSingleItem(document => document.Id == finalized.Id);
        retainedFinalized.RetentionExpiresAt.ShouldBeNull();
        remaining.Sum(document => document.Fields.Count).ShouldBe(6);
        var lineageCount = await Scenario.GetLineageCount(TestContext.Current.CancellationToken);
        lineageCount.ShouldBe(3);
        var hasRetentionIndex = await Scenario.HasRetentionIndex(TestContext.Current.CancellationToken);
        hasRetentionIndex.ShouldBeTrue();
    }

    [Fact]
    public async Task PurgeExpiredDrafts_runs_with_the_production_retry_strategy()
    {
        // Arrange
        var now = new DateTime(2026, 7, 11, 0, 0, 0, DateTimeKind.Utc);
        var expired = DocumentDraftInfrastructureTestData.CreateDraft(
            now.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        await Scenario.Seed(expired);

        // Act
        var removedCount = await Scenario.PurgeExpiredDraftsWithRetries(
            now,
            TestContext.Current.CancellationToken);

        // Assert
        removedCount.ShouldBe(1);
    }

    [Fact]
    public async Task PurgeExpiredDrafts_rolls_back_revision_deletion_when_lineage_cleanup_fails()
    {
        // Arrange
        var now = new DateTime(2026, 7, 11, 0, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(
            now.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        var expired = lineage.Revisions.ShouldHaveSingleItem();
        await Scenario.Seed(lineage);
        await Scenario.InstallLineageDeleteFailure(TestContext.Current.CancellationToken);

        // Act
        Func<Task> purge = async () =>
            _ = await Scenario.PurgeExpiredDrafts(now, TestContext.Current.CancellationToken);

        // Assert
        var exception = await purge.ShouldThrow<PostgresException>();
        exception.MessageText.ShouldBe("Injected lineage cleanup failure.");
        var remaining = await Scenario.GetDocuments(TestContext.Current.CancellationToken);
        remaining.Select(document => document.Id).ShouldContain(expired.Id);
        var lineageCount = await Scenario.GetLineageCount(TestContext.Current.CancellationToken);
        lineageCount.ShouldBe(1);
    }

    [Fact]
    public async Task Review_projection_reports_changed_source_and_template_as_bounded_warning_flags()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTime(2026, 7, 11, 0, 0, 0, DateTimeKind.Utc);
        var context = DocumentDraftInfrastructureTestData.CreateAuditContext();
        var lineage = DocumentLineage.Create(
            Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            DocumentDraftInfrastructureTestData.CreateContent("2"),
            now,
            context).Value;
        var draft = lineage.Revisions.ShouldHaveSingleItem();
        lineage.BeginReview(draft.Id, now, context).IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
        await Scenario.Seed(lineage);
        var currentSource = await Scenario.GetDocumentSourceVersion(draft.BookingId!.Value, ct);
        currentSource.Result.IsSuccess.ShouldBeTrue();

        // Act
        var projection = await Scenario.GetDocumentProjectionById(draft.Id, ct);

        // Assert
        var payload = JsonSerializer.SerializeToElement(projection.ShouldNotBeNull());
        var hasWarnings = payload.TryGetProperty("ReviewFreshnessWarnings", out var warnings);
        hasWarnings.ShouldBeTrue();
        warnings.GetInt32().ShouldBe(3);
        payload.GetProperty("SourceVersion").GetString().ShouldBe(draft.SourceVersion);
        payload.GetRawText().ShouldNotContain(currentSource.Result.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Manual_review_state_round_trips_through_the_database()
    {
        // Arrange
        var now = new DateTime(2026, 7, 11, 0, 0, 0, DateTimeKind.Utc);
        var context = DocumentDraftInfrastructureTestData.CreateAuditContext();
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(now);
        var initial = lineage.Revisions.ShouldHaveSingleItem();
        var changed = lineage.CreateRevision(initial.Id, DocumentDraftInfrastructureTestData.CreateContent("2"), now, context).Value;
        lineage.BeginReview(changed.Id, now, context).IsSuccess.ShouldBeTrue();
        var acknowledged = lineage.CreateRevision(changed.Id, DocumentDraftInfrastructureTestData.CreateContent("3"), now, context).Value;
        lineage.BeginReview(acknowledged.Id, now, context).IsSuccess.ShouldBeTrue();
        lineage.AcknowledgeChanges(acknowledged.Id, now, context).IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
        await Scenario.Seed(lineage);

        // Act
        var reloadedInitial = await Scenario.GetDocumentById(initial.Id, TestContext.Current.CancellationToken);
        var reloadedChanged = await Scenario.GetDocumentById(changed.Id, TestContext.Current.CancellationToken);
        var reloadedAcknowledged = await Scenario.GetDocumentById(acknowledged.Id, TestContext.Current.CancellationToken);
        var projection = await Scenario.GetDocumentProjectionById(changed.Id, TestContext.Current.CancellationToken);

        // Assert
        reloadedInitial.ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
        reloadedInitial.ManualReviewReasons.ShouldBe(DocumentManualReviewReasons.None);
        reloadedChanged.ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
        reloadedChanged.ManualReviewReasons.ShouldBe(
            DocumentManualReviewReasons.SourceChanged | DocumentManualReviewReasons.TemplateChanged);
        reloadedAcknowledged.ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
        reloadedAcknowledged.ManualReviewReasons.ShouldBe(
            DocumentManualReviewReasons.SourceChanged | DocumentManualReviewReasons.TemplateChanged);
        projection.ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
    }

    [Fact]
    public async Task PurgeExpiredDrafts_invalidates_a_stale_surviving_lineage()
    {
        // Arrange
        var now = new DateTime(2026, 7, 11, 0, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(
            now.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        var expired = lineage.Revisions.ShouldHaveSingleItem();
        var currentResult = lineage.CreateRevision(
            expired.Id,
            DocumentDraftInfrastructureTestData.CreateContent("2"),
            now,
            DocumentDraftInfrastructureTestData.CreateAuditContext());
        currentResult.IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
        await Scenario.Seed(lineage);

        // Act
        var conflictDetected = await Scenario.HasPurgeInvalidatedStaleLineage(
            currentResult.Value.Id,
            now,
            TestContext.Current.CancellationToken);

        // Assert
        var purgedRevision = await Scenario.GetDocumentById(
            expired.Id,
            TestContext.Current.CancellationToken);
        purgedRevision.ShouldBeNull();
        var survivingRevision = await Scenario.GetDocumentById(
            currentResult.Value.Id,
            TestContext.Current.CancellationToken);
        survivingRevision.ShouldNotBeNull();
        conflictDetected.ShouldBeTrue();
    }

    [Fact]
    public async Task PurgeExpiredDrafts_limits_the_batch_and_preserves_the_surviving_lineage_high_water_mark()
    {
        // Arrange
        var now = new DateTime(2026, 7, 21, 12, 0, 0, DateTimeKind.Utc);
        var firstCreatedAt = now
            .AddDays(-DocumentLimits.DraftRetentionDays)
            .AddMinutes(-501);
        var lineage = DocumentDraftInfrastructureTestData.CreateLineageWithRevisions(firstCreatedAt, 501);
        await Scenario.Seed(lineage);

        // Act
        var removedCount = await Scenario.PurgeExpiredDrafts(now, TestContext.Current.CancellationToken);

        // Assert
        removedCount.ShouldBe(500);
        var remaining = await Scenario.GetDocuments(TestContext.Current.CancellationToken);
        var survivor = remaining.ShouldHaveSingleItem();
        survivor.Revision.ShouldBe(501);

        var reloaded = await Scenario.GetLineageByDocumentId(
            survivor.Id,
            TestContext.Current.CancellationToken);
        var survivingLineage = reloaded.ShouldNotBeNull();
        survivingLineage.HighestRevision.ShouldBe(501);

        var nextRevision = survivingLineage.CreateRevision(
            survivor.Id,
            DocumentDraftInfrastructureTestData.CreateContent("502"),
            now,
            DocumentDraftInfrastructureTestData.CreateAuditContext());
        nextRevision.IsSuccess.ShouldBeTrue();
        nextRevision.Value.Revision.ShouldBe(502);
    }

    [Fact]
    public async Task A_stored_raster_data_URI_logo_round_trips_unchanged()
    {
        // Arrange
        var document = DocumentDraftInfrastructureTestData.CreateDraft(TimeProvider.System.GetUtcNow().UtcDateTime);

        // Act
        await Scenario.Seed(document);
        var documents = await Scenario.GetDocuments(TestContext.Current.CancellationToken);

        // Assert
        var logo = documents.ShouldHaveSingleItem().BrandingLogoUri.ShouldNotBeNull();
        logo.OriginalString.ShouldBe(DocumentLogoTestData.DataUri.OriginalString);
    }

    [Fact]
    public async Task PurgeExpiredIdempotencyEntries_removes_only_document_entries_at_or_before_the_cutoff()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var cutoff = new DateTimeOffset(2026, 7, 16, 12, 0, 0, TimeSpan.Zero);
        const string DocumentScope = "admin.documents.generate-contract-draft:booking";
        var owner = Guid.CreateVersion7().ToString("N");
        await Scenario.SeedIdempotencyEntry(DocumentScope, "before", cutoff.AddDays(-3), cutoff.AddSeconds(-1), owner, ct);
        await Scenario.SeedIdempotencyEntry(DocumentScope, "at", cutoff.AddDays(-3), cutoff, owner, ct);
        await Scenario.SeedIdempotencyEntry(DocumentScope, "after", cutoff.AddDays(-3), cutoff.AddSeconds(1), owner, ct);
        await Scenario.SeedIdempotencyEntry(DocumentScope, "abandoned", cutoff.AddSeconds(-1), null, owner, ct);
        await Scenario.SeedIdempotencyEntry("admin.payments.record:booking", "other-scope", cutoff.AddDays(-90), cutoff.AddDays(-90), ct);

        // Act
        var removed = await Scenario.PurgeExpiredIdempotencyEntries(cutoff, ct);

        // Assert
        removed.ShouldBe(3);
        var remainingKeys = await Scenario.GetIdempotencyKeys(ct);
        remainingKeys.ShouldBe(["after", "other-scope"]);
    }

    [Fact]
    public async Task GetById_preserves_persisted_template_field_order()
    {
        // Arrange
        var now = new DateTime(2026, 7, 11, 0, 0, 0, DateTimeKind.Utc);
        DocumentField[] fields =
        [
            DocumentField.Create("z-template-first", "Template first", "First value", DocumentPrivacyClassification.Public, false).Value,
            DocumentField.Create("a-template-second", "Template second", "Second value", DocumentPrivacyClassification.Operational, false).Value,
        ];
        var documentResult = DocumentDraft.Create(
            Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            "tour-service-contract",
            "1",
            "SOURCE-VERSION",
            fields,
            "BRANDING-VERSION",
            "Viajantes Turismo",
            null,
            brandingSourceRevision: 1,
            now);
        documentResult.IsSuccess.ShouldBeTrue();
        var document = documentResult.Value;
        await Scenario.Seed(document);

        // Act
        var reloaded = await Scenario.GetDocumentById(document.Id, TestContext.Current.CancellationToken);

        // Assert
        reloaded.ShouldNotBeNull().ShouldHaveFieldIdsInOrder(["z-template-first", "a-template-second"]);
    }

    [Fact]
    public async Task GetById_projects_the_complete_persisted_document()
    {
        // Arrange
        var createdAt = new DateTime(2026, 7, 21, 9, 0, 0, DateTimeKind.Utc);
        var updatedAt = createdAt.AddMinutes(1);
        var replacementCreatedAt = createdAt.AddMinutes(2);
        var reviewAt = createdAt.AddMinutes(3);
        var approvedAt = createdAt.AddMinutes(4);
        var finalizedAt = createdAt.AddMinutes(5);
        const string expectedOverride = "Welcome back, traveler";
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(createdAt);
        var first = lineage.Revisions.ShouldHaveSingleItem();
        var auditContext = DocumentDraftInfrastructureTestData.CreateAuditContext();
        lineage.UpdateField(first.Id, "greeting", expectedOverride, updatedAt, auditContext)
            .IsSuccess.ShouldBeTrue();
        var replacementContent = DocumentDraftInfrastructureTestData.CreateContent("2");
        var replacementResult = lineage.CreateRevision(
            first.Id,
            replacementContent,
            replacementCreatedAt,
            auditContext);
        replacementResult.IsSuccess.ShouldBeTrue();
        var replacement = replacementResult.Value;
        lineage.BeginReview(replacement.Id, reviewAt, auditContext).IsSuccess.ShouldBeTrue();
        lineage.AcknowledgeChanges(replacement.Id, reviewAt, auditContext).IsSuccess.ShouldBeTrue();
        lineage.Approve(replacement.Id, approvedAt, auditContext).IsSuccess.ShouldBeTrue();
        lineage.Finalize(replacement.Id, "artifact"u8.ToArray(), finalizedAt, auditContext)
            .IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
        await Scenario.Seed(lineage);

        // Act
        var result = await Scenario.GetDocumentProjectionById(
            replacement.Id,
            TestContext.Current.CancellationToken);

        // Assert
        var projection = result.ShouldNotBeNull();
        projection.Id.ShouldBe(replacement.Id);
        projection.BookingId.ShouldBe(replacement.BookingId);
        projection.Revision.ShouldBe(2);
        projection.TemplateId.ShouldBe(replacementContent.TemplateId);
        projection.TemplateVersion.ShouldBe(replacementContent.TemplateVersion);
        projection.SourceVersion.ShouldBe(replacementContent.SourceVersion);
        projection.Status.ShouldBe(DocumentStatusDto.Finalized);
        projection.CreatedAt.ShouldBe(replacementCreatedAt);
        projection.UpdatedAt.ShouldBe(finalizedAt);
        projection.FinalizedAt.ShouldBe(finalizedAt);
        projection.ReplacesDocumentId.ShouldBe(first.Id);
        projection.HasFinalizedArtifact.ShouldBeTrue();
        projection.Fields.Count.ShouldBe(2);
        projection.Fields[0].FieldId.ShouldBe("booking-reference");
        projection.Fields[0].Label.ShouldBe("Booking reference");
        projection.Fields[0].RenderedValue.ShouldBe("ABC123");
        projection.Fields[0].IsEditable.ShouldBeFalse();
        projection.Fields[1].FieldId.ShouldBe("greeting");
        projection.Fields[1].Label.ShouldBe("Greeting");
        projection.Fields[1].RenderedValue.ShouldBe(expectedOverride);
        projection.Fields[1].IsEditable.ShouldBeTrue();
    }

    [Fact]
    public async Task GetByDocumentId_rehydrates_version_and_revision_high_water_marks()
    {
        // Arrange
        var now = new DateTime(2026, 7, 11, 0, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(now);
        var first = lineage.Revisions.ShouldHaveSingleItem();
        var auditContext = DocumentDraftInfrastructureTestData.CreateAuditContext();
        var secondResult = lineage.CreateRevision(
            first.Id,
            DocumentDraftInfrastructureTestData.CreateContent("2"),
            now.AddMinutes(1),
            auditContext);
        secondResult.IsSuccess.ShouldBeTrue();
        var second = secondResult.Value;
        lineage.BeginReview(second.Id, now.AddMinutes(2), auditContext).IsSuccess.ShouldBeTrue();
        lineage.AcknowledgeChanges(second.Id, now.AddMinutes(2), auditContext).IsSuccess.ShouldBeTrue();
        lineage.Approve(second.Id, now.AddMinutes(3), auditContext).IsSuccess.ShouldBeTrue();
        lineage.Finalize(second.Id, "artifact"u8.ToArray(), now.AddMinutes(4), auditContext).IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
        await Scenario.Seed(lineage);

        // Act
        var reloaded = await Scenario.GetLineageByDocumentId(second.Id, TestContext.Current.CancellationToken);
        var reloadedLineage = reloaded.ShouldNotBeNull();
        var thirdResult = reloadedLineage.CreateRevision(
            second.Id,
            DocumentDraftInfrastructureTestData.CreateContent("3"),
            now.AddMinutes(5),
            auditContext);

        // Assert
        reloadedLineage.HighestFinalizedRevision.ShouldBe(2);
        reloadedLineage.HighestRevision.ShouldBe(3);
        reloadedLineage.Version.ShouldBe(6);
        thirdResult.IsSuccess.ShouldBeTrue();
        thirdResult.Value.Revision.ShouldBe(3);
    }

    [Fact]
    public async Task GetAuditMetadataById_returns_only_document_audit_identifiers()
    {
        // Arrange
        var document = DocumentDraftInfrastructureTestData.CreateDraft(TimeProvider.System.GetUtcNow().UtcDateTime);
        await Scenario.Seed(document);

        // Act
        var metadata = await Scenario.GetAuditMetadataById(document.Id, TestContext.Current.CancellationToken);

        // Assert
        var auditMetadata = metadata.ShouldNotBeNull();
        auditMetadata.BookingId.ShouldBe(document.BookingId);
        auditMetadata.Revision.ShouldBe(document.Revision);
    }

    [Fact]
    public async Task DocumentLineage_rejects_concurrent_revision_updates()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftInfrastructureTestData.CreateDraft(now);
        await Scenario.Seed(document);

        // Act
        var conflictDetected = await Scenario.HasConcurrentLineageUpdateConflict(
            document.Id,
            now,
            TestContext.Current.CancellationToken);

        // Assert
        conflictDetected.ShouldBeTrue();
    }

    [Fact]
    public async Task Concurrent_initial_generation_persists_exactly_one_revision_one()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var first = DocumentDraftInfrastructureTestData.CreateDraft(now, bookingId);
        var second = DocumentDraftInfrastructureTestData.CreateDraft(now, bookingId);

        // Act
        var errors = await Scenario.SaveInitialRevisionsConcurrently(
            first,
            second,
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetDocuments(TestContext.Current.CancellationToken);

        // Assert
        errors.Count(error => error is null).ShouldBe(1);
        errors.ShouldHaveSingleItem(error => error is DocumentRevisionConflictException);
        var document = persisted.ShouldHaveSingleItem(item => item.BookingId == bookingId);
        document.Revision.ShouldBe(1);
    }

    [Fact]
    public async Task Concurrent_regeneration_allocates_exactly_one_revision_two()
    {
        // Arrange
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(now);
        var initial = lineage.Revisions.ShouldHaveSingleItem();
        await Scenario.Seed(lineage);

        // Act
        var errors = await Scenario.SaveReplacementRevisionsConcurrently(
            initial.Id,
            now.AddMinutes(1),
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetDocuments(TestContext.Current.CancellationToken);
        var lineageDocuments = persisted
            .Where(document => document.DocumentLineageId == lineage.Id)
            .OrderBy(document => document.Revision)
            .ToArray();

        // Assert
        errors.Count(error => error is null).ShouldBe(1);
        errors.ShouldHaveSingleItem(error => error is DocumentRevisionConflictException or DbUpdateConcurrencyException);
        lineageDocuments.Select(document => document.Revision).ShouldBe([1, 2]);
    }

    [Fact]
    public async Task Lineage_reads_finalized_metadata_without_hydrating_artifact_bytes()
    {
        // Arrange
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentDraftInfrastructureTestData.CreateApprovedLineage(now);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        var auditContext = DocumentDraftInfrastructureTestData.CreateAuditContext();
        lineage.Finalize(documentId, "sealed artifact"u8.ToArray(), now.AddMinutes(1), auditContext).IsSuccess.ShouldBeTrue();
        await Scenario.Seed(lineage);

        // Act
        var ct = TestContext.Current.CancellationToken;
        var loaded = await Scenario.GetLineageByDocumentId(documentId, ct);
        var sealedContent = await Scenario.ReadFinalizedArtifactContent(documentId, ct);

        // Assert
        var revision = loaded.ShouldNotBeNull().GetRevision(documentId).ShouldNotBeNull();
        revision.HasAvailableFinalizedArtifact.ShouldBeTrue();
        revision.FinalizedArtifactName.ShouldBe($"document-{documentId:N}-r1.html");
        revision.CopyFinalizedArtifactContent().ShouldBeNull();
        sealedContent.ShouldNotBeNull().ToArray().ShouldBe("sealed artifact"u8.ToArray());
    }

    [Fact]
    public async Task Artifact_migration_preserves_existing_bytes_and_limits_new_writes()
    {
        // Arrange
        const string initialMigration = "20261111091530_InitialAdmin";
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentDraftInfrastructureTestData.CreateApprovedLineage(now);
        var originalRevision = lineage.Revisions.ShouldHaveSingleItem();
        var documentId = originalRevision.Id;
        var auditContext = DocumentDraftInfrastructureTestData.CreateAuditContext();
        lineage.Finalize(documentId, "sealed artifact"u8.ToArray(), now.AddMinutes(1), auditContext).IsSuccess.ShouldBeTrue();
        await Scenario.Seed(lineage);
        var ct = TestContext.Current.CancellationToken;
        var legacyBytes = new byte[DocumentLimits.MaxFinalizedArtifactBytes + 1];
        legacyBytes[0] = 41;
        legacyBytes[^1] = 43;
        var legacyDigest = Convert.ToHexStringLower(SHA256.HashData(legacyBytes));
        await Scenario.MigrateTo(initialMigration, ct);
        await using var connection = new NpgsqlConnection(Scenario.ConnectionString);
        await connection.OpenAsync(ct);
        await using var legacyWrite = new NpgsqlCommand(
            """UPDATE "DocumentDrafts" SET "FinalizedArtifactContent" = @bytes WHERE "Id" = @id""", connection);
        legacyWrite.Parameters.AddWithValue("bytes", legacyBytes);
        legacyWrite.Parameters.AddWithValue("id", documentId);
        var legacyRowsUpdated = await legacyWrite.ExecuteNonQueryAsync(ct);
        legacyRowsUpdated.ShouldBe(1);

        // Act
        await Scenario.MigrateTo(null, ct);
        var migrated = await Scenario.ReadFinalizedArtifactContent(documentId, ct);
        var migratedRevision = await Scenario.GetDocumentById(documentId, ct);
        await using var newWrite = new NpgsqlCommand(
            """UPDATE "DocumentArtifactBodies" SET "Content" = @bytes WHERE "DocumentId" = @id""", connection);
        newWrite.Parameters.AddWithValue("bytes", legacyBytes);
        newWrite.Parameters.AddWithValue("id", documentId);
        Func<Task> update = () => newWrite.ExecuteNonQueryAsync(ct);
        var failure = await update.ShouldThrow<PostgresException>();
        await Scenario.MigrateTo(initialMigration, ct);
        await using var legacyRead = new NpgsqlCommand(
            """SELECT "FinalizedArtifactContent" FROM "DocumentDrafts" WHERE "Id" = @id""", connection);
        legacyRead.Parameters.AddWithValue("id", documentId);
        var rolledBack = await legacyRead.ExecuteScalarAsync(ct);

        // Assert
        migrated.ShouldNotBeNull().ToArray().ShouldBe(legacyBytes);
        migratedRevision.ShouldNotBeNull();
        migratedRevision.BrandingSourceRevision.ShouldBe(originalRevision.BrandingSourceRevision);
        migratedRevision.FinalizedArtifactLength.ShouldBe(legacyBytes.Length);
        migratedRevision.FinalizedArtifactSha256.ShouldBe(legacyDigest);
        migratedRevision.FinalizedArtifactContentType.ShouldBeNull();
        migratedRevision.FinalizedArtifactRendererVersion.ShouldBeNull();
        migratedRevision.FinalizedArtifactRetentionPolicy.ShouldBe("DOC-RET-1.0");
        migratedRevision.RetentionExpiresAt.ShouldBeNull();
        failure.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        rolledBack.ShouldBeOfType<byte[]>().ShouldBe(legacyBytes);
    }

    [Theory]
    [InlineData("another payload")]
    [InlineData("short")]
    [InlineData(null)]
    public async Task A_finalized_artifact_is_unavailable_when_the_stored_bytes_are_missing_or_changed(string? replacement)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentDraftInfrastructureTestData.CreateApprovedLineage(now);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        var auditContext = DocumentDraftInfrastructureTestData.CreateAuditContext();
        lineage.Finalize(documentId, "sealed artifact"u8.ToArray(), now.AddMinutes(1), auditContext).IsSuccess.ShouldBeTrue();
        await Scenario.Seed(lineage);
        var original = await Scenario.ReadFinalizedArtifactContent(documentId, ct);
        await using var connection = new NpgsqlConnection(Scenario.ConnectionString);
        await connection.OpenAsync(ct);
        var statement = replacement is null
            ? """DELETE FROM "DocumentArtifactBodies" WHERE "DocumentId" = @id"""
            : """UPDATE "DocumentArtifactBodies" SET "Content" = @bytes WHERE "DocumentId" = @id""";
        await using var change = new NpgsqlCommand(statement, connection);
        if (replacement is not null)
        {
            change.Parameters.AddWithValue("bytes", Encoding.UTF8.GetBytes(replacement));
        }
        change.Parameters.AddWithValue("id", documentId);
        var affected = await change.ExecuteNonQueryAsync(ct);

        // Act
        var stored = await Scenario.ReadFinalizedArtifactContent(documentId, ct);

        // Assert
        affected.ShouldBe(1);
        original.ShouldNotBeNull().ToArray().ShouldBe("sealed artifact"u8.ToArray());
        stored.ShouldBeNull();
    }

    [Fact]
    public async Task Operator_reconciliation_can_distinguish_retained_artifacts_that_delivery_withholds()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var superseded = DocumentDraftInfrastructureTestData.CreateFinalizedDraft(now);
        var voided = DocumentDraftInfrastructureTestData.CreateFinalizedDraft(now);
        var active = DocumentDraftInfrastructureTestData.CreateFinalizedDraft(now);
        var missing = DocumentDraftInfrastructureTestData.CreateFinalizedDraft(now);
        var draft = DocumentDraftInfrastructureTestData.CreateDraft(now);
        superseded.Supersede(now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        voided.Void(DocumentVoidReason.AdministrativeVoid, now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        await Scenario.Seed(superseded, voided, active, missing, draft);
        await using var connection = new NpgsqlConnection(Scenario.ConnectionString);
        await connection.OpenAsync(ct);
        await using var change = new NpgsqlCommand(
            """
            UPDATE "DocumentArtifactBodies" SET "Content" = convert_to('tampered', 'UTF8') WHERE "DocumentId" = @voided;
            DELETE FROM "DocumentArtifactBodies" WHERE "DocumentId" = @missing;
            """, connection);
        change.Parameters.AddWithValue("voided", voided.Id);
        change.Parameters.AddWithValue("missing", missing.Id);
        var changed = await change.ExecuteNonQueryAsync(ct);
        await using var dataSource = NpgsqlDataSource.Create(Scenario.ConnectionString);
        // Act
        var first = await FinalizedArtifactIntegrityReader.ReadPage(dataSource, afterId: null, pageSize: 2, ct);
        var second = await FinalizedArtifactIntegrityReader.ReadPage(dataSource, first[^1].Id, pageSize: 2, ct);
        var exhausted = await FinalizedArtifactIntegrityReader.ReadPage(dataSource, second[^1].Id, pageSize: 2, ct);
        var withheldIntact = await Scenario.ReadFinalizedArtifactContent(superseded.Id, ct);
        var withheldCorrupt = await Scenario.ReadFinalizedArtifactContent(voided.Id, ct);
        var deliverable = await Scenario.ReadFinalizedArtifactContent(active.Id, ct);

        // Assert
        changed.ShouldBe(2);
        first.Count.ShouldBe(2);
        second.Count.ShouldBe(2);
        exhausted.ShouldBeEmpty();
        PostgreSqlArtifactIntegrityResult[] expected =
        [
            new(superseded.Id, PostgreSqlArtifactIntegrityStatus.Intact),
            new(voided.Id, PostgreSqlArtifactIntegrityStatus.DigestMismatch),
            new(active.Id, PostgreSqlArtifactIntegrityStatus.Intact),
            new(missing.Id, PostgreSqlArtifactIntegrityStatus.MissingBody)
        ];
        first.Concat(second).ShouldBe(expected.OrderBy(result => result.Id));
        withheldIntact.ShouldBeNull();
        withheldCorrupt.ShouldBeNull();
        deliverable.ShouldNotBeNull();
    }

    [Fact]
    public async Task Artifact_report_command_outputs_only_integrity_and_continues_after_a_cursor()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var finalized = DocumentDraftInfrastructureTestData.CreateFinalizedDraft(now);
        var draft = DocumentDraftInfrastructureTestData.CreateDraft(now);
        await Scenario.Seed(finalized, draft);

        // Act
        var initial = await PostgreSqlDocumentStoreScenario.RunArtifactReport(Scenario.ConnectionString, ct);
        var continued = await PostgreSqlDocumentStoreScenario.RunArtifactReport(Scenario.ConnectionString, ct, "--after", finalized.Id.ToString("D"));

        // Assert
        initial.ExitCode.ShouldBe(0);
        initial.StandardError.ShouldBeEmpty();
        initial.StandardOutput.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .ShouldBe(["revision_id\tintegrity", $"{finalized.Id:D}\tIntact"]);
        continued.ExitCode.ShouldBe(0);
        continued.StandardOutput.TrimEnd().ShouldBe("revision_id\tintegrity");
    }

    [Theory]
    [InlineData(null, null, 2, "A dedicated artifact report PostgreSQL connection is required.")]
    [InlineData("invalid-cursor", null, 2, "Usage: report finalized-artifacts [--after <revision-id>]")]
    [InlineData(null, "not-a-connection-string", 1, "The artifact integrity report could not be read.")]
    public async Task Artifact_report_refuses_invalid_input_with_safe_diagnostics(
        string? cursor,
        string? reportConnection,
        int exitCode,
        string diagnostic)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        string[] arguments = cursor is null ? [] : ["--after", cursor];

        // Act
        var result = await PostgreSqlDocumentStoreScenario.RunArtifactReport(reportConnection, ct, arguments);

        // Assert
        result.ExitCode.ShouldBe(exitCode);
        result.StandardOutput.ShouldBeEmpty();
        result.StandardError.TrimEnd().ShouldBe(diagnostic);
    }

    [Fact]
    public async Task Concurrent_finalization_of_one_revision_commits_exactly_once()
    {
        // Arrange
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentDraftInfrastructureTestData.CreateApprovedLineage(now);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        await Scenario.Seed(lineage);
        var auditContext = DocumentDraftInfrastructureTestData.CreateAuditContext();

        // Act
        var errors = await Scenario.SaveLineageMutationsConcurrently(
            documentId,
            loaded => loaded.Finalize(documentId, "first"u8.ToArray(), now.AddMinutes(1), auditContext),
            loaded => loaded.Finalize(documentId, "second"u8.ToArray(), now.AddMinutes(2), auditContext),
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetDocumentById(documentId, TestContext.Current.CancellationToken);

        // Assert
        errors.Count(error => error is null).ShouldBe(1);
        errors.ShouldHaveSingleItem(error => error is DocumentRevisionConflictException or DbUpdateConcurrencyException);
        var document = persisted.ShouldNotBeNull();
        document.Status.ShouldBe(DocumentStatus.Finalized);
        var artifact = document.CopyFinalizedArtifactContent().ShouldNotBeNull().ToArray();
        artifact.ShouldBeOneOf("first"u8.ToArray(), "second"u8.ToArray());
    }

    [Fact]
    public async Task Concurrent_field_edit_committed_first_rejects_the_overlapping_finalization()
    {
        // Arrange
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentDraftInfrastructureTestData.CreateApprovedLineage(now);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        await Scenario.Seed(lineage);
        var auditContext = DocumentDraftInfrastructureTestData.CreateAuditContext();

        // Act
        var errors = await Scenario.SaveOverlappingLineageMutations(
            documentId,
            loaded => loaded.UpdateField(documentId, "greeting", "Edited greeting", now.AddMinutes(1), auditContext),
            loaded => loaded.Finalize(documentId, "artifact"u8.ToArray(), now.AddMinutes(2), auditContext),
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetDocumentById(documentId, TestContext.Current.CancellationToken);

        // Assert
        errors[0].ShouldBeNull();
        errors[1].ShouldBeOfType<DbUpdateConcurrencyException>();
        var document = persisted.ShouldNotBeNull();
        document.Status.ShouldBe(DocumentStatus.InReview);
        document.FinalizedAt.ShouldBeNull();
        var greeting = document.Fields.Where(field => field.FieldId == "greeting").ShouldHaveSingleItem();
        greeting.StaffOverride.ShouldBe("Edited greeting");
        greeting.RenderedValue.ShouldBe("Edited greeting");
        greeting.Value.ShouldBe("Dear customer");
    }

    [Fact]
    public async Task Concurrent_finalization_committed_first_rejects_the_overlapping_field_edit()
    {
        // Arrange
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentDraftInfrastructureTestData.CreateApprovedLineage(now);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        await Scenario.Seed(lineage);
        var auditContext = DocumentDraftInfrastructureTestData.CreateAuditContext();

        // Act
        var errors = await Scenario.SaveOverlappingLineageMutations(
            documentId,
            loaded => loaded.Finalize(documentId, "artifact"u8.ToArray(), now.AddMinutes(2), auditContext),
            loaded => loaded.UpdateField(documentId, "greeting", "Edited greeting", now.AddMinutes(1), auditContext),
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetDocumentById(documentId, TestContext.Current.CancellationToken);

        // Assert
        errors[0].ShouldBeNull();
        errors[1].ShouldBeOfType<DbUpdateConcurrencyException>();
        var document = persisted.ShouldNotBeNull();
        document.Status.ShouldBe(DocumentStatus.Finalized);
        document.CopyFinalizedArtifactContent().ShouldNotBeNull().ToArray().ShouldBe("artifact"u8.ToArray());
        var greeting = document.Fields.Where(field => field.FieldId == "greeting").ShouldHaveSingleItem();
        greeting.StaffOverride.ShouldBeNull();
        greeting.RenderedValue.ShouldBe("Dear customer");
    }

    [Fact]
    public async Task Concurrent_same_key_generation_persists_one_success_one_conflict_and_no_replay_audit()
    {
        // Arrange
        const string requestMarker = "SYNTHETIC_TEMPLATE_INPUT_942C";
        var bookingId = Guid.CreateVersion7();
        var now = new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc);
        var first = DocumentDraftInfrastructureTestData.CreateDraft(now, bookingId);
        var second = DocumentDraftInfrastructureTestData.CreateDraft(now, bookingId);
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var requestFingerprint = DocumentCommandIdempotency.CreateRequestFingerprint(
            requestMarker,
            "1");

        // Act
        var (Attempts, Replay) = await Scenario.GenerateWithSameKeyConcurrently(
            first,
            second,
            key,
            requestFingerprint,
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetDocuments(TestContext.Current.CancellationToken);
        var audits = await Scenario.GetDocumentAuditsForBooking(bookingId, TestContext.Current.CancellationToken);
        var idempotencyState = await Scenario.GetIdempotencyState(
            bookingId,
            key,
            TestContext.Current.CancellationToken);

        // Assert
        Attempts.Count(attempt => attempt.IsSuccess).ShouldBe(1);
        Attempts.ShouldHaveSingleItem(attempt => attempt.IsFailure)
            .Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        var returnedDocumentIds = Attempts
            .Where(attempt => attempt.IsSuccess)
            .Select(attempt => attempt.Value)
            .Append(Replay.Value)
            .Distinct()
            .ToArray();
        returnedDocumentIds.ShouldHaveSingleItem();
        persisted.ShouldHaveSingleItem(document => document.BookingId == bookingId)
            .Id.ShouldBe(returnedDocumentIds[0]);
        var successfulAudit = audits.ShouldHaveSingleItem(audit => audit.Outcome == DocumentAuditOutcome.Succeeded);
        successfulAudit.Operation.ShouldBe(DocumentAuditOperation.Generate);
        var rejectedAudit = audits.ShouldHaveSingleItem(audit => audit.Outcome == DocumentAuditOutcome.Rejected);
        rejectedAudit.Operation.ShouldBe(DocumentAuditOperation.Generate);
        rejectedAudit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        rejectedAudit.DocumentId.ShouldBeNull();
        rejectedAudit.BookingId.ShouldBe(bookingId);
        rejectedAudit.DocumentRevision.ShouldBeNull();
        var auditJson = JsonSerializer.Serialize(audits);
        auditJson.ShouldNotContain(requestMarker, StringComparison.Ordinal);
        auditJson.ShouldNotContain(requestFingerprint, StringComparison.Ordinal);
        idempotencyState.ShouldBe("Completed");
    }

    [Fact]
    public async Task SaveEntities_translates_duplicate_lineage_constraint()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var now = new DateTime(2026, 7, 18, 0, 0, 0, DateTimeKind.Utc);
        var first = DocumentDraftInfrastructureTestData.CreateDraft(now, bookingId);
        var second = DocumentDraftInfrastructureTestData.CreateDraft(now.AddMinutes(1), bookingId);

        // Act
        Func<Task> save = async () =>
            await Scenario.SaveDuplicateRevisions(first, second, TestContext.Current.CancellationToken);

        // Assert
        var conflict = await save.ShouldThrow<DocumentRevisionConflictException>();
        var updateException = conflict.InnerException.ShouldBeOfType<UniqueConstraintViolationException>().InnerException.ShouldBeOfType<DbUpdateException>();
        var postgresException = updateException.InnerException.ShouldBeOfType<PostgresException>();
        postgresException.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.ShouldBe("UX_DocumentLineages_BookingId_Type");
    }

    [Fact]
    public async Task SaveEntities_translates_duplicate_revision_constraint()
    {
        // Arrange
        var now = new DateTime(2026, 7, 21, 12, 0, 0, DateTimeKind.Utc);
        var existing = DocumentDraftInfrastructureTestData.CreateDraft(now);
        await Scenario.Seed(existing);
        var duplicate = DocumentDraftInfrastructureTestData.CreateDraft(now.AddMinutes(1));

        // Act
        Func<Task> save = async () => await Scenario.SaveDuplicateRevision(
            existing.DocumentLineageId,
            duplicate,
            TestContext.Current.CancellationToken);

        // Assert
        var conflict = await save.ShouldThrow<DocumentRevisionConflictException>();
        var updateException = conflict.InnerException.ShouldBeOfType<UniqueConstraintViolationException>().InnerException.ShouldBeOfType<DbUpdateException>();
        var postgresException = updateException.InnerException.ShouldBeOfType<PostgresException>();
        postgresException.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.ShouldBe("UX_DocumentDrafts_DocumentLineageId_Revision");
    }

    [Fact]
    public async Task SaveEntities_translates_duplicate_booking_type_revision_constraint()
    {
        // Arrange
        var now = new DateTime(2026, 7, 22, 12, 0, 0, DateTimeKind.Utc);
        var first = DocumentDraftInfrastructureTestData.CreateDraft(now);
        var second = DocumentDraftInfrastructureTestData.CreateDraft(now.AddMinutes(1));

        // Act
        Func<Task> save = async () => await Scenario.SaveDuplicateBookingTypeRevision(
            first,
            second,
            TestContext.Current.CancellationToken);

        // Assert
        var conflict = await save.ShouldThrow<DocumentRevisionConflictException>();
        var updateException = conflict.InnerException.ShouldBeOfType<UniqueConstraintViolationException>().InnerException.ShouldBeOfType<DbUpdateException>();
        var postgresException = updateException.InnerException.ShouldBeOfType<PostgresException>();
        postgresException.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.ShouldBe("UX_DocumentDrafts_BookingId_Type_Revision");
    }

    [Fact]
    public async Task SaveEntities_does_not_translate_an_unrelated_unique_constraint()
    {
        // Act
        Func<Task> save = async () => await Scenario.SaveDuplicateTourIdentifier(
            TestContext.Current.CancellationToken);

        // Assert
        var updateException = await save.ShouldThrow<DbUpdateException>();
        updateException.ShouldNotBeOfType<DocumentRevisionConflictException>();
        var postgresException = updateException.InnerException.ShouldBeOfType<PostgresException>();
        postgresException.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.ShouldBe("IX_Tours_Identifier");
    }

    [Fact]
    public async Task SaveEntities_rejects_multiple_active_finalized_revisions_in_one_lineage()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var now = new DateTime(2026, 7, 18, 0, 0, 0, DateTimeKind.Utc);
        var first = DocumentDraftInfrastructureTestData.CreateFinalizedDraft(now, bookingId);
        var secondResult = first.CreateRevision(
            "tour-service-contract",
            "2",
            Guid.CreateVersion7().ToString("N"),
            first.Fields,
            Guid.CreateVersion7().ToString("N"),
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            now.AddMinutes(1));
        secondResult.IsSuccess.ShouldBeTrue();
        var second = secondResult.Value;
        second.BeginReview(now).IsSuccess.ShouldBeTrue();
        second.Approve(now).IsSuccess.ShouldBeTrue();
        second.Finalize("second"u8.ToArray(), now).IsSuccess.ShouldBeTrue();

        // Act
        Func<Task> save = async () =>
            await Scenario.SaveDuplicateRevisions(first, second, TestContext.Current.CancellationToken);

        // Assert
        var conflict = await save.ShouldThrow<DocumentRevisionConflictException>();
        var postgresException = conflict.InnerException.ShouldBeOfType<PostgresException>();
        postgresException.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.ShouldBe("UQ_DocumentDrafts_ActiveFinalizedLineage");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(BookingStatus.Pending)]
    public async Task SaveEntities_rejects_documents_for_pending_and_missing_bookings(BookingStatus? bookingStatus)
    {
        // Arrange
        var document = DocumentDraftInfrastructureTestData.CreateDraft(TimeProvider.System.GetUtcNow().UtcDateTime);

        // Act
        Func<Task> save = async () =>
            await Scenario.SaveDocumentForBookingStatus(document, bookingStatus, TestContext.Current.CancellationToken);

        // Assert
        var conflict = await save.ShouldThrow<DocumentBookingEligibilityConflictException>();
        var updateException = conflict.InnerException.ShouldBeOfType<DbUpdateException>();
        var postgresException = updateException.InnerException.ShouldBeOfType<PostgresException>();
        postgresException.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        postgresException.ConstraintName.ShouldBe("CK_DocumentDrafts_BookingEligibility");
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed)]
    [InlineData(BookingStatus.Completed)]
    public async Task SaveEntities_accepts_documents_for_eligible_bookings(BookingStatus bookingStatus)
    {
        // Arrange
        var document = DocumentDraftInfrastructureTestData.CreateDraft(TimeProvider.System.GetUtcNow().UtcDateTime);

        // Act
        await Scenario.SaveDocumentForBookingStatus(document, bookingStatus, TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetDocumentById(document.Id, TestContext.Current.CancellationToken);

        // Assert
        persisted.ShouldNotBeNull().Id.ShouldBe(document.Id);
    }

    [Fact]
    public async Task SaveEntities_skips_the_booking_eligibility_trigger_for_a_tour_document()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourId = Guid.CreateVersion7();
        var lineage = DocumentDraftInfrastructureTestData.CreateTourLineage(TimeProvider.System.GetUtcNow().UtcDateTime, tourId);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;

        // Act
        await Scenario.SaveTourDocument(lineage, ct);
        var persisted = await Scenario.GetDocumentById(documentId, ct);

        // Assert
        var revision = persisted.ShouldNotBeNull();
        revision.TourId.ShouldBe(tourId);
        revision.BookingId.ShouldBeNull();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task The_document_schema_rejects_a_source_naming_both_or_neither_booking_and_tour(bool lineageRow, bool namesBoth)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourId = Guid.CreateVersion7();
        var lineage = DocumentDraftInfrastructureTestData.CreateTourLineage(TimeProvider.System.GetUtcNow().UtcDateTime, tourId);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        var id = lineageRow ? lineage.Id : documentId;
        await Scenario.SaveTourDocument(lineage, ct);
        Guid? bookingId = namesBoth ? Guid.CreateVersion7() : null;
        Guid? storedTourId = namesBoth ? tourId : null;

        // Act
        var update = () => Scenario.UpdateDocumentSource(lineageRow, id, bookingId, storedTourId, ct);

        // Assert
        var rejected = await update.ShouldThrow<PostgresException>();
        rejected.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        rejected.ConstraintName.ShouldBe(lineageRow ? DocumentDraftSchema.LineageSourceConstraint : DocumentDraftSchema.DraftSourceConstraint);
        var stored = await Scenario.GetDocumentById(documentId, ct);
        stored.ShouldNotBeNull().TourId.ShouldBe(tourId);
    }
}
