using SharedKernel.BuildingBlocks;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Idempotency;
using SharedKernel.Npgsql;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentStorePostgreSqlTests(AppHostPostgreSqlFixture fixture) : IAsyncLifetime, IClassFixture<AppHostPostgreSqlFixture>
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
        var draft = DocumentInfrastructureTestData.CreateDocument(new DateTimeOffset(2026, 7, 11, 0, 0, 0, TimeSpan.Zero));
        await Scenario.Seed(draft);

        // Act
        var clearRevision = () => Scenario.ClearBrandingSourceRevision(draft.Latest().Id, ct);

        // Assert
        var rejected = await clearRevision.ShouldThrow<PostgresException>();
        rejected.SqlState.ShouldBe(PostgresErrorCodes.NotNullViolation);
        rejected.ColumnName.ShouldBe("BrandingSourceRevision");
        var reloaded = await Scenario.GetDocument(draft.Latest().Id, ct);
        reloaded.ShouldNotBeNull().Revisions.ShouldHaveSingleItem().BrandingSourceRevision.ShouldBe(1);
    }

    [Fact]
    public async Task PurgeExpiredDrafts_deletes_only_expired_unfinalized_documents()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 11, 0, 0, 0, TimeSpan.Zero);
        var expired = DocumentInfrastructureTestData.CreateDocument(now.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        var boundaryExpired = DocumentInfrastructureTestData.CreateDocument(now.AddDays(-DocumentLimits.DraftRetentionDays));
        var future = DocumentInfrastructureTestData.CreateDocument(now.AddDays(-DocumentLimits.DraftRetentionDays).AddMinutes(1));
        var current = DocumentInfrastructureTestData.CreateDocument(now);
        var finalized = DocumentInfrastructureTestData.CreateFinalizedDocument(now.AddYears(-1));
        await Scenario.Seed(expired, boundaryExpired, future, current, finalized);

        // Act
        var removedCount = await Scenario.PurgeExpiredDrafts(now, TestContext.Current.CancellationToken);

        // Assert
        removedCount.ShouldBe(2);
        var remaining = await Scenario.GetRevisions(TestContext.Current.CancellationToken);
        remaining.Select(revision => revision.Id).ShouldContain(future.Latest().Id);
        remaining.Select(revision => revision.Id).ShouldContain(current.Latest().Id);
        remaining.Select(revision => revision.Id).ShouldContain(finalized.Latest().Id);
        remaining.Select(revision => revision.Id).ShouldNotContain(expired.Latest().Id);
        remaining.Select(revision => revision.Id).ShouldNotContain(boundaryExpired.Latest().Id);
        var retainedFinalized = remaining.ShouldHaveSingleItem(revision => revision.Id == finalized.Latest().Id);
        retainedFinalized.RetentionExpiresAt.ShouldBeNull();
        var documentCount = await Scenario.GetDocumentCount(TestContext.Current.CancellationToken);
        documentCount.ShouldBe(3);
        var hasRetentionIndex = await Scenario.HasRetentionIndex(TestContext.Current.CancellationToken);
        hasRetentionIndex.ShouldBeTrue();
    }

    [Fact]
    public async Task PurgeExpiredDrafts_rolls_back_revision_deletion_when_lineage_cleanup_fails()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 11, 0, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateDocument(now.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        var expired = document.Latest();
        await Scenario.Seed(document);
        await Scenario.InstallLineageDeleteFailure(TestContext.Current.CancellationToken);

        // Act
        Func<Task> purge = async () =>
            _ = await Scenario.PurgeExpiredDrafts(now, TestContext.Current.CancellationToken);

        // Assert
        var exception = await purge.ShouldThrow<DbUpdateException>();
        exception.InnerException.ShouldBeOfType<PostgresException>().MessageText.ShouldBe("Injected lineage cleanup failure.");
        var remaining = await Scenario.GetRevisions(TestContext.Current.CancellationToken);
        remaining.Select(revision => revision.Id).ShouldContain(expired.Id);
        var documentCount = await Scenario.GetDocumentCount(TestContext.Current.CancellationToken);
        documentCount.ShouldBe(1);
    }

    [Fact]
    public async Task Review_projection_reports_changed_source_and_template_as_bounded_warning_flags()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTimeOffset(2026, 7, 11, 0, 0, 0, TimeSpan.Zero);
        var bookingId = Guid.CreateVersion7();
        var document = TravelDocumentBuilder.Create(
            createdAt: now, draft: DocumentInfrastructureTestData.CreateDraft(bookingId, templateVersion: "2"));
        var draft = document.Latest();
        document.BeginReview(draft.Id, now).IsSuccess.ShouldBeTrue();
        document.Lineage.ClearPendingAuditEntries();
        await Scenario.Seed(document);
        var currentSource = await Scenario.GetDocumentSourceVersion(bookingId, ct);
        currentSource.Result.IsSuccess.ShouldBeTrue();

        // Act
        var projection = await Scenario.GetDocumentProjectionById(draft.Id, ct);

        // Assert
        var payload = JsonSerializer.SerializeToElement(projection.ShouldNotBeNull());
        var hasWarnings = payload.TryGetProperty("ReviewFreshnessWarnings", out var warnings);
        hasWarnings.ShouldBeTrue();
        warnings.GetInt32().ShouldBe(3);
        payload.GetProperty("SourceVersion").GetString().ShouldBe(draft.Origin.SourceVersion);
        payload.GetRawText().ShouldNotContain(currentSource.Result.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Manual_review_state_round_trips_through_the_database()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 11, 0, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateDocument(now);
        var bookingId = document.Lineage.SourceId;
        var initial = document.Latest().Id;
        var changed = document.Regenerated(initial, now, DocumentInfrastructureTestData.CreateDraft(bookingId, "2")).Id;
        document.BeginReview(changed, now).IsSuccess.ShouldBeTrue();
        var acknowledged = document.Regenerated(changed, now, DocumentInfrastructureTestData.CreateDraft(bookingId, "3")).Id;
        document.BeginReview(acknowledged, now).IsSuccess.ShouldBeTrue();
        document.AcknowledgeChanges(acknowledged, DocumentInfrastructureTestData.CreateAuditContext()).IsSuccess.ShouldBeTrue();
        document.ClearDomainEvents();
        document.Lineage.ClearPendingAuditEntries();
        await Scenario.Seed(document);

        // Act
        var stored = await Scenario.GetDocument(initial, TestContext.Current.CancellationToken);
        var reloaded = stored.ShouldNotBeNull();
        var projection = await Scenario.GetDocumentProjectionById(changed, TestContext.Current.CancellationToken);

        // Assert
        var reloadedInitial = reloaded.GetFacts(initial).ShouldNotBeNull();
        reloadedInitial.RequiresManualReview.ShouldBeFalse();
        reloadedInitial.ManualReviewReasons.ShouldBe(DocumentManualReviewReasons.None);
        var reloadedChanged = reloaded.GetFacts(changed).ShouldNotBeNull();
        reloadedChanged.RequiresManualReview.ShouldBeTrue();
        reloadedChanged.ManualReviewReasons.ShouldBe(
            DocumentManualReviewReasons.SourceChanged | DocumentManualReviewReasons.TemplateChanged);
        var reloadedAcknowledged = reloaded.GetFacts(acknowledged).ShouldNotBeNull();
        reloadedAcknowledged.RequiresManualReview.ShouldBeFalse();
        reloadedAcknowledged.ManualReviewReasons.ShouldBe(
            DocumentManualReviewReasons.SourceChanged | DocumentManualReviewReasons.TemplateChanged);
        projection.ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
    }

    [Fact]
    public async Task PurgeExpiredDrafts_invalidates_a_stale_surviving_lineage()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 11, 0, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateDocument(now.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        var expired = document.Latest();
        var current = document.Regenerated(expired.Id, now, DocumentInfrastructureTestData.CreateDraft(document.Lineage.SourceId, "2"));
        await Scenario.Seed(document);

        // Act
        var conflictDetected = await Scenario.HasPurgeInvalidatedStaleLineage(
            current.Id,
            now,
            TestContext.Current.CancellationToken);

        // Assert
        var purgedRevision = await Scenario.GetRevision(
            expired.Id,
            TestContext.Current.CancellationToken);
        purgedRevision.ShouldBeNull();
        var survivingRevision = await Scenario.GetRevision(
            current.Id,
            TestContext.Current.CancellationToken);
        survivingRevision.ShouldNotBeNull();
        conflictDetected.ShouldBeTrue();
    }

    [Fact]
    public async Task Reading_a_draft_that_a_purge_removes_meanwhile_finds_no_document()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTimeOffset(2026, 7, 21, 12, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateFinalizedDocument(now.AddDays(-DocumentLimits.DraftRetentionDays - 2));
        var kept = document.Latest();
        var expired = document.Regenerated(kept.Id, now.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        await Scenario.Seed(document);

        // Act
        var projection = await Scenario.GetDocumentProjectionDuringPurge(expired.Id, now, ct);

        // Assert
        projection.ShouldBeNull();
        var remaining = await Scenario.GetRevisions(ct);
        remaining.ShouldHaveSingleItem().Id.ShouldBe(kept.Id);
    }

    [Fact]
    public async Task PurgeExpiredDrafts_limits_the_batch_and_preserves_the_surviving_lineage_high_water_mark()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 21, 12, 0, 0, TimeSpan.Zero);
        var firstCreatedAt = now
            .AddDays(-DocumentLimits.DraftRetentionDays)
            .AddMinutes(-51);
        var document = DocumentInfrastructureTestData.CreateDocumentWithRevisions(firstCreatedAt, 51);
        await Scenario.Seed(document);

        // Act
        var removedCount = await Scenario.PurgeExpiredDrafts(now, TestContext.Current.CancellationToken);

        // Assert
        removedCount.ShouldBe(50);
        var remaining = await Scenario.GetRevisions(TestContext.Current.CancellationToken);
        var survivor = remaining.ShouldHaveSingleItem();
        survivor.Number.ShouldBe(51);

        var stored = await Scenario.GetDocument(survivor.Id, TestContext.Current.CancellationToken);
        var reloaded = stored.ShouldNotBeNull();
        reloaded.Lineage.HighestRevision.ShouldBe(51);

        var nextRevision = reloaded.Regenerated(
            survivor.Id, now, DocumentInfrastructureTestData.CreateDraft(reloaded.Lineage.SourceId, "52"));
        nextRevision.Number.ShouldBe(52);
    }

    [Fact]
    public async Task A_stored_raster_data_URI_logo_round_trips_unchanged()
    {
        // Arrange
        var document = DocumentInfrastructureTestData.CreateDocument(TimeProvider.System.GetUtcNow());

        // Act
        await Scenario.Seed(document);
        var documents = await Scenario.GetRevisions(TestContext.Current.CancellationToken);

        // Assert
        var logo = documents.ShouldHaveSingleItem().Content.Branding.ShouldNotBeNull().LogoUri.ShouldNotBeNull();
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
        var now = new DateTimeOffset(2026, 7, 11, 0, 0, 0, TimeSpan.Zero);
        DocumentContentField[] fields =
        [
            new("z-template-first", "Template first", "First value", DocumentPrivacyClassification.Public, IsEditable: false),
            new("a-template-second", "Template second", "Second value", DocumentPrivacyClassification.Operational, IsEditable: false),
        ];
        var document = TravelDocumentBuilder.Create(
            createdAt: now, draft: TravelDocumentBuilder.Draft(Guid.CreateVersion7(), content: TravelDocumentBuilder.Content(fields)));
        await Scenario.Seed(document);

        // Act
        var reloaded = await Scenario.GetRevision(document.Latest().Id, TestContext.Current.CancellationToken);

        // Assert
        reloaded.ShouldNotBeNull().Content.Sections.SelectMany(section => section.Fields).Select(field => field.Id).ToArray()
            .ShouldBe(["z-template-first", "a-template-second"]);
    }

    [Fact]
    public async Task GetById_projects_the_complete_persisted_document()
    {
        // Arrange
        var createdAt = new DateTimeOffset(2026, 7, 21, 9, 0, 0, TimeSpan.Zero);
        var updatedAt = createdAt.AddMinutes(1);
        var replacementCreatedAt = createdAt.AddMinutes(2);
        var reviewAt = createdAt.AddMinutes(3);
        var approvedAt = createdAt.AddMinutes(4);
        var finalizedAt = createdAt.AddMinutes(5);
        const string expectedOverride = "Welcome back, traveler";
        var document = DocumentInfrastructureTestData.CreateDocument(createdAt);
        var first = document.Latest();
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();
        var replacementDraft = DocumentInfrastructureTestData.CreateDraft(document.Lineage.SourceId, "2");
        await Scenario.Seed(document);
        var changed = await Scenario.Change(
            first.Id,
            loaded =>
            {
                loaded.EditField(first.Id, "greeting", expectedOverride, updatedAt, auditContext).IsSuccess.ShouldBeTrue();
                var revision = loaded.Regenerated(first.Id, replacementCreatedAt, replacementDraft);
                loaded.BeginReview(revision.Id, reviewAt).IsSuccess.ShouldBeTrue();
                loaded.AcknowledgeChanges(revision.Id, auditContext).IsSuccess.ShouldBeTrue();
                loaded.Approve(revision.Id, approvedAt).IsSuccess.ShouldBeTrue();
                return loaded.Finalize(revision.Id, "artifact"u8.ToArray(), finalizedAt);
            },
            TestContext.Current.CancellationToken);
        var replacement = changed.Latest();

        // Act
        var result = await Scenario.GetDocumentProjectionById(
            replacement.Id,
            TestContext.Current.CancellationToken);

        // Assert
        var projection = result.ShouldNotBeNull();
        projection.Id.ShouldBe(replacement.Id);
        projection.BookingId.ShouldBe(document.BookingId);
        projection.Revision.ShouldBe(2);
        projection.TemplateId.ShouldBe(replacementDraft.Origin.TemplateId);
        projection.TemplateVersion.ShouldBe(replacementDraft.Origin.TemplateVersion);
        projection.SourceVersion.ShouldBe(replacementDraft.Origin.SourceVersion);
        projection.Status.ShouldBe(DocumentStatusDto.Finalized);
        projection.CreatedAt.ShouldBe(replacementCreatedAt.UtcDateTime);
        projection.UpdatedAt.ShouldBe(finalizedAt.UtcDateTime);
        projection.FinalizedAt.ShouldBe(finalizedAt.UtcDateTime);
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
        var now = new DateTimeOffset(2026, 7, 11, 0, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateDocument(now);
        var first = document.Latest();
        var second = document.Regenerated(
            first.Id, now.AddMinutes(1), DocumentInfrastructureTestData.CreateDraft(document.Lineage.SourceId, "2"));
        _ = document.Finalized(second.Id, "artifact"u8.ToArray(), now.AddMinutes(4));
        await Scenario.Seed(document);

        // Act
        var stored = await Scenario.GetDocument(second.Id, TestContext.Current.CancellationToken);
        var reloaded = stored.ShouldNotBeNull();
        var third = reloaded.Regenerated(
            second.Id, now.AddMinutes(5), DocumentInfrastructureTestData.CreateDraft(document.Lineage.SourceId, "3"));

        // Assert
        reloaded.Lineage.HighestFinalizedRevision.ShouldBe(2);
        reloaded.Lineage.HighestRevision.ShouldBe(3);
        reloaded.Version.ShouldBe(document.Version);
        third.Number.ShouldBe(3);
    }

    [Fact]
    public async Task GetAuditMetadataById_returns_only_document_audit_identifiers()
    {
        // Arrange
        var document = DocumentInfrastructureTestData.CreateDocument(TimeProvider.System.GetUtcNow());
        await Scenario.Seed(document);

        // Act
        var metadata = await Scenario.GetAuditMetadataById(document.Latest().Id, TestContext.Current.CancellationToken);

        // Assert
        var auditMetadata = metadata.ShouldNotBeNull();
        auditMetadata.BookingId.ShouldBe(document.BookingId);
        auditMetadata.Revision.ShouldBe(1);
    }

    [Fact]
    public async Task A_document_rejects_concurrent_revision_updates()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = DocumentInfrastructureTestData.CreateDocument(now);
        await Scenario.Seed(document);

        // Act
        var conflictDetected = await Scenario.HasConcurrentUpdateConflict(
            document.Latest().Id,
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
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var first = DocumentInfrastructureTestData.CreateDocument(now, bookingId);
        var second = DocumentInfrastructureTestData.CreateDocument(now, bookingId);

        // Act
        var errors = await Scenario.SaveInitialRevisionsConcurrently(
            first,
            second,
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetRevisions(TestContext.Current.CancellationToken);

        // Assert
        errors.Count(error => error is null).ShouldBe(1);
        errors.ShouldHaveSingleItem(error => error is DocumentRevisionConflictException);
        var revision = persisted.ShouldHaveSingleItem();
        revision.Origin.SourceId.ShouldBe(bookingId);
        revision.Number.ShouldBe(1);
    }

    [Fact]
    public async Task Concurrent_regeneration_allocates_exactly_one_revision_two()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateDocument(now);
        var initial = document.Latest();
        await Scenario.Seed(document);

        // Act
        var errors = await Scenario.SaveReplacementRevisionsConcurrently(
            initial.Id,
            now.AddMinutes(1),
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetRevisions(TestContext.Current.CancellationToken);

        // Assert
        errors.Count(error => error is null).ShouldBe(1);
        errors.ShouldHaveSingleItem(error => error is DocumentRevisionConflictException or ConcurrencyConflictException);
        persisted.Select(revision => revision.Number).ShouldBe([1, 2]);
    }

    [Fact]
    public async Task Lineage_reads_finalized_metadata_without_hydrating_artifact_bytes()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateApprovedDocument(now);
        var documentId = document.Latest().Id;
        document.Finalize(documentId, "sealed artifact"u8.ToArray(), now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        document.Lineage.ClearPendingAuditEntries();
        await Scenario.Seed(document);

        // Act
        var ct = TestContext.Current.CancellationToken;
        var loaded = await Scenario.GetDocument(documentId, ct);
        var sealedContent = await Scenario.ReadFinalizedArtifactContent(documentId, ct);

        // Assert
        var revision = loaded.ShouldNotBeNull().Revision(documentId);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        revision.Artifact.ShouldNotBeNull().Name.ShouldBe($"document-{documentId:N}-r1.html");
        sealedContent.ShouldNotBeNull().ToArray().ShouldBe("sealed artifact"u8.ToArray());
    }

    [Fact]
    public async Task The_artifact_store_rejects_an_empty_body()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateApprovedDocument(now);
        var documentId = document.Latest().Id;
        document.Finalize(documentId, "sealed artifact"u8.ToArray(), now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        document.Lineage.ClearPendingAuditEntries();
        await Scenario.Seed(document);
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new NpgsqlConnection(Scenario.ConnectionString);
        await connection.OpenAsync(ct);
        await using var emptyWrite = new NpgsqlCommand(
            """UPDATE "DocumentArtifactBodies" SET "Content" = @bytes WHERE "RevisionId" = @id""", connection);
        emptyWrite.Parameters.AddWithValue("bytes", Array.Empty<byte>());
        emptyWrite.Parameters.AddWithValue("id", documentId);

        // Act
        Func<Task> update = () => emptyWrite.ExecuteNonQueryAsync(ct);
        var failure = await update.ShouldThrow<PostgresException>();
        var retained = await Scenario.ReadFinalizedArtifactContent(documentId, ct);

        // Assert
        failure.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        failure.ConstraintName.ShouldBe("CK_DocumentArtifactBodies_ContentLength");
        retained.ShouldNotBeNull().ToArray().ShouldBe("sealed artifact"u8.ToArray());
    }

    [Fact]
    public async Task The_artifact_store_rejects_a_body_above_the_finalized_artifact_limit()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateApprovedDocument(now);
        var documentId = document.Latest().Id;
        document.Finalize(documentId, "sealed artifact"u8.ToArray(), now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        document.Lineage.ClearPendingAuditEntries();
        await Scenario.Seed(document);
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new NpgsqlConnection(Scenario.ConnectionString);
        await connection.OpenAsync(ct);
        await using var oversizedWrite = new NpgsqlCommand(
            """UPDATE "DocumentArtifactBodies" SET "Content" = @bytes WHERE "RevisionId" = @id""", connection);
        oversizedWrite.Parameters.AddWithValue("bytes", new byte[DocumentLimits.MaxFinalizedArtifactBytes + 1]);
        oversizedWrite.Parameters.AddWithValue("id", documentId);

        // Act
        Func<Task> update = () => oversizedWrite.ExecuteNonQueryAsync(ct);
        var failure = await update.ShouldThrow<PostgresException>();
        var retained = await Scenario.ReadFinalizedArtifactContent(documentId, ct);

        // Assert
        failure.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        failure.ConstraintName.ShouldBe("CK_DocumentArtifactBodies_MaxContentLength");
        retained.ShouldNotBeNull().ToArray().ShouldBe("sealed artifact"u8.ToArray());
    }

    [Theory]
    [InlineData("another payload")]
    [InlineData("short")]
    [InlineData(null)]
    public async Task A_finalized_artifact_is_unavailable_when_the_stored_bytes_are_missing_or_changed(string? replacement)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateApprovedDocument(now);
        var documentId = document.Latest().Id;
        document.Finalize(documentId, "sealed artifact"u8.ToArray(), now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        document.Lineage.ClearPendingAuditEntries();
        await Scenario.Seed(document);
        var original = await Scenario.ReadFinalizedArtifactContent(documentId, ct);
        await using var connection = new NpgsqlConnection(Scenario.ConnectionString);
        await connection.OpenAsync(ct);
        var statement = replacement is null
            ? """DELETE FROM "DocumentArtifactBodies" WHERE "RevisionId" = @id"""
            : """UPDATE "DocumentArtifactBodies" SET "Content" = @bytes WHERE "RevisionId" = @id""";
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
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var superseded = DocumentInfrastructureTestData.CreateFinalizedDocument(now);
        var voided = DocumentInfrastructureTestData.CreateFinalizedDocument(now);
        var active = DocumentInfrastructureTestData.CreateFinalizedDocument(now);
        var missing = DocumentInfrastructureTestData.CreateFinalizedDocument(now);
        var draft = DocumentInfrastructureTestData.CreateDocument(now);
        var superseding = superseded.Regenerated(
            superseded.Latest().Id, now.AddMinutes(1), DocumentInfrastructureTestData.CreateDraft(superseded.Lineage.SourceId));
        _ = superseded.Finalized(superseding.Id, "artifact"u8.ToArray(), now.AddMinutes(2));
        voided.Void(
            voided.Latest().Id, DocumentVoidReason.AdministrativeVoid, now.AddMinutes(1), DocumentInfrastructureTestData.CreateAuditContext())
            .IsSuccess.ShouldBeTrue();
        voided.Lineage.ClearPendingAuditEntries();
        var supersededId = superseded.Lineage.Revisions[0].Id;
        var voidedId = voided.Latest().Id;
        var activeId = active.Latest().Id;
        var missingId = missing.Latest().Id;
        await Scenario.Seed(superseded, voided, active, missing, draft);
        await using var connection = new NpgsqlConnection(Scenario.ConnectionString);
        await connection.OpenAsync(ct);
        await using var change = new NpgsqlCommand(
            """
            UPDATE "DocumentArtifactBodies" SET "Content" = convert_to('tampered', 'UTF8') WHERE "RevisionId" = @voided;
            DELETE FROM "DocumentArtifactBodies" WHERE "RevisionId" = @missing;
            """, connection);
        change.Parameters.AddWithValue("voided", voidedId);
        change.Parameters.AddWithValue("missing", missingId);
        var changed = await change.ExecuteNonQueryAsync(ct);
        await using var dataSource = NpgsqlDataSource.Create(Scenario.ConnectionString);
        // Act
        var first = await FinalizedArtifactIntegrityReader.ReadPage(dataSource, afterId: null, pageSize: 2, ct);
        var second = await FinalizedArtifactIntegrityReader.ReadPage(dataSource, first[^1].Id, pageSize: 2, ct);
        var third = await FinalizedArtifactIntegrityReader.ReadPage(dataSource, second[^1].Id, pageSize: 2, ct);
        var exhausted = await FinalizedArtifactIntegrityReader.ReadPage(dataSource, third[^1].Id, pageSize: 2, ct);
        var withheldIntact = await Scenario.ReadFinalizedArtifactContent(supersededId, ct);
        var withheldCorrupt = await Scenario.ReadFinalizedArtifactContent(voidedId, ct);
        var deliverable = await Scenario.ReadFinalizedArtifactContent(activeId, ct);

        // Assert
        changed.ShouldBe(2);
        first.Count.ShouldBe(2);
        second.Count.ShouldBe(2);
        third.Count.ShouldBe(1);
        exhausted.ShouldBeEmpty();
        PostgreSqlArtifactIntegrityResult[] expected =
        [
            new(supersededId, PostgreSqlArtifactIntegrityStatus.Intact),
            new(superseding.Id, PostgreSqlArtifactIntegrityStatus.Intact),
            new(voidedId, PostgreSqlArtifactIntegrityStatus.DigestMismatch),
            new(activeId, PostgreSqlArtifactIntegrityStatus.Intact),
            new(missingId, PostgreSqlArtifactIntegrityStatus.MissingBody)
        ];
        first.Concat(second).Concat(third).ShouldBe(expected.OrderBy(result => result.Id));
        withheldIntact.ShouldBeNull();
        withheldCorrupt.ShouldBeNull();
        deliverable.ShouldNotBeNull();
    }

    [Fact]
    public async Task Artifact_report_command_outputs_only_integrity_and_continues_after_a_cursor()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var finalized = DocumentInfrastructureTestData.CreateFinalizedDocument(now);
        var draft = DocumentInfrastructureTestData.CreateDocument(now);
        await Scenario.Seed(finalized, draft);

        // Act
        var initial = await PostgreSqlDocumentStoreScenario.RunArtifactReport(Scenario.ConnectionString, ct);
        var continued = await PostgreSqlDocumentStoreScenario.RunArtifactReport(Scenario.ConnectionString, ct, "--after", finalized.Latest().Id.ToString("D"));

        // Assert
        initial.ExitCode.ShouldBe(0);
        initial.StandardError.ShouldBeEmpty();
        initial.StandardOutput.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .ShouldBe(["revision_id\tintegrity", $"{finalized.Latest().Id:D}\tIntact"]);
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
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var approved = DocumentInfrastructureTestData.CreateApprovedDocument(now);
        var documentId = approved.Latest().Id;
        await Scenario.Seed(approved);

        // Act
        var errors = await Scenario.SaveMutationsConcurrently(
            documentId,
            loaded => loaded.Finalize(documentId, "first"u8.ToArray(), now.AddMinutes(1)),
            loaded => loaded.Finalize(documentId, "second"u8.ToArray(), now.AddMinutes(2)),
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetRevision(documentId, TestContext.Current.CancellationToken);
        var artifact = await Scenario.ReadFinalizedArtifactContent(documentId, TestContext.Current.CancellationToken);

        // Assert
        errors.Count(error => error is null).ShouldBe(1);
        errors.ShouldHaveSingleItem(error => error is ConcurrencyConflictException or UniqueConstraintViolationException);
        persisted.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        artifact.ShouldNotBeNull().ToArray().ShouldBeOneOf("first"u8.ToArray(), "second"u8.ToArray());
    }

    [Fact]
    public async Task Concurrent_field_edit_committed_first_rejects_the_overlapping_finalization()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var approved = DocumentInfrastructureTestData.CreateApprovedDocument(now);
        var documentId = approved.Latest().Id;
        await Scenario.Seed(approved);
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();

        // Act
        var errors = await Scenario.SaveOverlappingMutations(
            documentId,
            loaded => loaded.EditField(documentId, "greeting", "Edited greeting", now.AddMinutes(1), auditContext),
            loaded => loaded.Finalize(documentId, "artifact"u8.ToArray(), now.AddMinutes(2)),
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetRevision(documentId, TestContext.Current.CancellationToken);

        // Assert
        errors[0].ShouldBeNull();
        errors[1].ShouldBeOfType<ConcurrencyConflictException>();
        var document = persisted.ShouldNotBeNull();
        document.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        document.FinalizedAt.ShouldBeNull();
        var greeting = document.Content.FindField("greeting").ShouldNotBeNull();
        greeting.StaffOverride.ShouldBe("Edited greeting");
        greeting.RenderedValue.ShouldBe("Edited greeting");
        greeting.Value.ShouldBe("Dear customer");
    }

    [Fact]
    public async Task Concurrent_finalization_committed_first_rejects_the_overlapping_field_edit()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);
        var approved = DocumentInfrastructureTestData.CreateApprovedDocument(now);
        var documentId = approved.Latest().Id;
        await Scenario.Seed(approved);
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();

        // Act
        var errors = await Scenario.SaveOverlappingMutations(
            documentId,
            loaded => loaded.Finalize(documentId, "artifact"u8.ToArray(), now.AddMinutes(2)),
            loaded => loaded.EditField(documentId, "greeting", "Edited greeting", now.AddMinutes(1), auditContext),
            TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetRevision(documentId, TestContext.Current.CancellationToken);
        var artifact = await Scenario.ReadFinalizedArtifactContent(documentId, TestContext.Current.CancellationToken);

        // Assert
        errors[0].ShouldBeNull();
        errors[1].ShouldBeOfType<ConcurrencyConflictException>();
        var document = persisted.ShouldNotBeNull();
        document.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        artifact.ShouldNotBeNull().ToArray().ShouldBe("artifact"u8.ToArray());
        var greeting = document.Content.FindField("greeting").ShouldNotBeNull();
        greeting.StaffOverride.ShouldBeNull();
        greeting.RenderedValue.ShouldBe("Dear customer");
    }

    [Fact]
    public async Task Concurrent_same_key_generation_stores_one_document_and_answers_both_requests_with_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var bookingId = await Scenario.SeedConfirmedBooking(new DateTime(2026, 7, 24, 12, 0, 0, DateTimeKind.Utc), ct);
        await Scenario.SeedDocumentBranding(ct);
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));

        // Act
        var (attempts, replay) = await Scenario.GenerateWithSameKeyConcurrently(bookingId, key, ct);
        var persisted = await Scenario.GetRevisions(ct);
        var audits = await Scenario.GetDocumentAuditsForBooking(bookingId, ct);
        var idempotencyState = await Scenario.GetIdempotencyState(bookingId, key, ct);

        // Assert
        var revision = persisted.ShouldHaveSingleItem();
        attempts.Select(attempt => attempt.Value).ShouldBe([revision.Id, revision.Id]);
        replay.Value.ShouldBe(revision.Id);
        var audit = audits.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(DocumentAuditOperation.Generate);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        audit.DocumentId.ShouldBe(revision.Id);
        idempotencyState.ShouldBe("Completed");
    }

    [Fact]
    public async Task A_second_document_for_the_booking_and_type_is_a_conflict()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var now = new DateTimeOffset(2026, 7, 18, 0, 0, 0, TimeSpan.Zero);
        var first = DocumentInfrastructureTestData.CreateDocument(now, bookingId);
        var second = DocumentInfrastructureTestData.CreateDocument(now.AddMinutes(1), bookingId);

        // Act
        Func<Task> save = async () =>
            await Scenario.SaveDocuments(first, second, TestContext.Current.CancellationToken);

        // Assert
        var conflict = await save.ShouldThrow<DocumentRevisionConflictException>();
        var updateException = conflict.InnerException.ShouldBeOfType<UniqueConstraintViolationException>().InnerException.ShouldBeOfType<DbUpdateException>();
        var postgresException = updateException.InnerException.ShouldBeOfType<PostgresException>();
        postgresException.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.ShouldBe(TravelDocumentSchema.BookingUniqueIndex);
    }

    [Fact]
    public async Task SaveEntities_does_not_report_an_unrelated_unique_constraint_as_a_document_conflict()
    {
        // Act
        Func<Task> save = async () => await Scenario.SaveDuplicateTourIdentifier(
            TestContext.Current.CancellationToken);

        // Assert
        var uniqueException = await save.ShouldThrow<UniqueConstraintViolationException>();
        var updateException = uniqueException.InnerException.ShouldBeOfType<DbUpdateException>();
        var postgresException = updateException.InnerException.ShouldBeOfType<PostgresException>();
        postgresException.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.ShouldBe("IX_Tours_Identifier");
    }

    [Fact]
    public async Task The_document_schema_rejects_two_active_finalized_revisions_of_one_document()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTimeOffset(2026, 7, 18, 0, 0, 0, TimeSpan.Zero);
        var document = DocumentInfrastructureTestData.CreateFinalizedDocument(now);
        var superseded = document.Latest();
        var active = document.Regenerated(
            superseded.Id, now.AddMinutes(1), DocumentInfrastructureTestData.CreateDraft(document.Lineage.SourceId, "2"));
        _ = document.Finalized(active.Id, "second"u8.ToArray(), now.AddMinutes(2));
        await Scenario.Seed(document);

        // Act
        Func<Task> reactivate = () => Scenario.ForceFinalizedStatus(superseded.Id, ct);

        // Assert
        var rejected = await reactivate.ShouldThrow<PostgresException>();
        rejected.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        rejected.ConstraintName.ShouldBe("UQ_revisions_ActiveFinalizedLineage");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(BookingStatus.Pending)]
    public async Task SaveEntities_rejects_documents_for_pending_and_missing_bookings(BookingStatus? bookingStatus)
    {
        // Arrange
        var document = DocumentInfrastructureTestData.CreateDocument(TimeProvider.System.GetUtcNow());

        // Act
        Func<Task> save = async () =>
            await Scenario.SaveDocumentForBookingStatus(document, bookingStatus, TestContext.Current.CancellationToken);

        // Assert
        var conflict = await save.ShouldThrow<DocumentBookingEligibilityConflictException>();
        var updateException = conflict.InnerException.ShouldBeOfType<DbUpdateException>();
        var postgresException = updateException.InnerException.ShouldBeOfType<PostgresException>();
        postgresException.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        postgresException.ConstraintName.ShouldBe(TravelDocumentSchema.BookingEligibilityConstraint);
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed)]
    [InlineData(BookingStatus.Completed)]
    public async Task SaveEntities_accepts_documents_for_eligible_bookings(BookingStatus bookingStatus)
    {
        // Arrange
        var document = DocumentInfrastructureTestData.CreateDocument(TimeProvider.System.GetUtcNow());

        // Act
        await Scenario.SaveDocumentForBookingStatus(document, bookingStatus, TestContext.Current.CancellationToken);
        var persisted = await Scenario.GetDocument(document.Latest().Id, TestContext.Current.CancellationToken);

        // Assert
        persisted.ShouldNotBeNull().Id.ShouldBe(document.Id);
    }

    [Fact]
    public async Task SaveEntities_skips_the_booking_eligibility_trigger_for_a_tour_document()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourId = Guid.CreateVersion7();
        var document = DocumentInfrastructureTestData.CreateTourDocument(TimeProvider.System.GetUtcNow(), tourId);

        // Act
        await Scenario.SaveTourDocument(document, ct);
        var persisted = await Scenario.GetDocument(document.Latest().Id, ct);

        // Assert
        var stored = persisted.ShouldNotBeNull();
        stored.TourId.ShouldBe(tourId);
        stored.BookingId.ShouldBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_document_schema_rejects_a_source_naming_both_or_neither_booking_and_tour(bool namesBoth)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourId = Guid.CreateVersion7();
        var document = DocumentInfrastructureTestData.CreateTourDocument(TimeProvider.System.GetUtcNow(), tourId);
        await Scenario.SaveTourDocument(document, ct);
        Guid? bookingId = namesBoth ? Guid.CreateVersion7() : null;
        Guid? storedTourId = namesBoth ? tourId : null;

        // Act
        var update = () => Scenario.UpdateDocumentSource(document.Id, bookingId, storedTourId, ct);

        // Assert
        var rejected = await update.ShouldThrow<PostgresException>();
        rejected.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        rejected.ConstraintName.ShouldBe(TravelDocumentSchema.SourceConstraint);
        var stored = await Scenario.GetDocument(document.Latest().Id, ct);
        stored.ShouldNotBeNull().TourId.ShouldBe(tourId);
    }

    [Fact]
    public async Task ListForBooking_lists_every_revision_of_the_bookings_contract_and_briefing_newest_first()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var created = new DateTimeOffset(2026, 7, 11, 0, 0, 0, TimeSpan.Zero);
        var bookingId = Guid.CreateVersion7();
        var contract = DocumentInfrastructureTestData.CreateFinalizedDocument(created, bookingId);
        var first = contract.Latest();
        _ = contract.Regenerated(first.Id, created.AddMinutes(1), DocumentInfrastructureTestData.CreateDraft(bookingId, "2"));
        var second = contract.Latest();
        var briefing = TravelDocumentBuilder.Create(bookingId, created, DocumentType.PartnerBriefing);
        var instructions = TravelDocumentBuilder.Create(bookingId, created, DocumentType.PaymentInstructions);
        var otherBooking = DocumentInfrastructureTestData.CreateDocument(created);
        await Scenario.Seed(contract, briefing, instructions, otherBooking);

        // Act
        var documents = await Scenario.ListDocumentsOfBooking(bookingId, ct);

        // Assert
        documents.Select(document => (document.Id, document.Type, document.Revision, document.Status)).ShouldBe(
        [
            (second.Id, DocumentTypeDto.BookingConfirmationContract, 2, DocumentStatusDto.DraftGenerated),
            (first.Id, DocumentTypeDto.BookingConfirmationContract, 1, DocumentStatusDto.Finalized),
            (briefing.Latest().Id, DocumentTypeDto.PartnerBriefing, 1, DocumentStatusDto.DraftGenerated)
        ]);
        documents[0].UpdatedAt.ShouldBe(second.UpdatedAt.UtcDateTime);
    }

}
