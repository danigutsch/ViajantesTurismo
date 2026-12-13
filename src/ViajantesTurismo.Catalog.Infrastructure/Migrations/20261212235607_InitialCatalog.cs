using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Catalog.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261212235607_InitialCatalog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "operations");

        migrationBuilder.EnsureSchema(
            name: "messaging");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:unaccent", ",,");

        migrationBuilder.CreateTable(
            name: "CatalogGalleryPlacementIntents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CatalogTourId = table.Column<Guid>(type: "uuid", nullable: false),
                Sequence = table.Column<long>(type: "bigint", nullable: false),
                AcceptedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PhotoIds = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                CoverId = table.Column<Guid>(type: "uuid", nullable: true),
                CanPublish = table.Column<bool>(type: "boolean", nullable: false),
                AppendsUploadedPhoto = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogGalleryPlacementIntents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CatalogTourReadModels",
            columns: table => new
            {
                CatalogTourId = table.Column<Guid>(type: "uuid", nullable: false),
                AdminTourId = table.Column<Guid>(type: "uuid", nullable: false),
                Identifier = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Title = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Slug = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Summary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                Itinerary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                SeoTitle = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                SeoDescription = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                StreamVersion = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                GalleryPosition = table.Column<long>(type: "bigint", nullable: false),
                GalleryPhotoIds = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                GalleryCoverId = table.Column<Guid>(type: "uuid", nullable: true),
                PresentationPosition = table.Column<long>(type: "bigint", nullable: false),
                PublicationPosition = table.Column<long>(type: "bigint", nullable: false),
                Position = table.Column<long>(type: "bigint", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogTourReadModels", x => x.CatalogTourId);
            });

        migrationBuilder.CreateTable(
            name: "CatalogTourRetirements",
            columns: table => new
            {
                AdminTourId = table.Column<Guid>(type: "uuid", nullable: false),
                RetirementId = table.Column<Guid>(type: "uuid", nullable: false),
                WithdrawnAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogTourRetirements", x => x.AdminTourId);
            });

        migrationBuilder.CreateTable(
            name: "CatalogTourStreams",
            columns: table => new
            {
                StreamId = table.Column<string>(type: "text", nullable: false),
                Slug = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                PublicationRevision = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogTourStreams", x => x.StreamId);
            });

        migrationBuilder.CreateTable(
            name: "gallery_access_audit",
            schema: "operations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Access = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                CatalogTourId = table.Column<Guid>(type: "uuid", nullable: true),
                Sequence = table.Column<long>(type: "bigint", nullable: true),
                WorkflowCorrelationId = table.Column<Guid>(type: "uuid", nullable: true),
                Found = table.Column<bool>(type: "boolean", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_gallery_access_audit", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "idempotency_keys",
            schema: "messaging",
            columns: table => new
            {
                Scope = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Key = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                State = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ResultFingerprint = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                RetentionOwner = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_idempotency_keys", x => new { x.Scope, x.Key });
            });

        migrationBuilder.CreateTable(
            name: "outbox_messages",
            schema: "messaging",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EnvelopeSpec = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                EnvelopeSpecVersion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                EventId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Source = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                EventType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                EventVersion = table.Column<int>(type: "integer", nullable: true),
                Time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Subject = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                DataContentType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                DataSchema = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                Payload = table.Column<string>(type: "text", nullable: true),
                PayloadEncoding = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ExtensionAttributesJson = table.Column<string>(type: "text", nullable: true),
                EnqueuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                WorkflowCorrelationId = table.Column<Guid>(type: "uuid", nullable: true),
                PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                PublishAttempts = table.Column<int>(type: "integer", nullable: false),
                LastPublishAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                NextPublishAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastPublishError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                ClaimedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ClaimedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_outbox_messages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PhotoCreditAuditRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ImageId = table.Column<Guid>(type: "uuid", nullable: false),
                Operation = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ActorId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PhotoCreditAuditRecords", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PhotoCredits",
            columns: table => new
            {
                ImageId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                CreatorName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                CreatorKind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                WorkTitle = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                SourceUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                License = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                LicenseTermsUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PhotoCredits", x => x.ImageId);
            });

        migrationBuilder.CreateTable(
            name: "PublicContent",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                Key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                SourceLanguage = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: false),
                PublicationState = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublicContent", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PublicMediaImages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                SourceObjectKey = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                Checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ContentType = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                Width = table.Column<int>(type: "integer", nullable: false),
                Height = table.Column<int>(type: "integer", nullable: false),
                ProcessingStatus = table.Column<string>(type: "text", nullable: false),
                AltText = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Caption = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                IsDecorative = table.Column<bool>(type: "boolean", nullable: false),
                RequiresHumanReview = table.Column<bool>(type: "boolean", nullable: false),
                IsAiGenerated = table.Column<bool>(type: "boolean", nullable: false),
                UploadFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Tags = table.Column<List<string>>(type: "text[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublicMediaImages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "transport_messages",
            schema: "messaging",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ConsumerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                EnvelopeSpec = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                EnvelopeSpecVersion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                EventId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Source = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                EventType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                EventVersion = table.Column<int>(type: "integer", nullable: true),
                Time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Subject = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                DataContentType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                DataSchema = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                Payload = table.Column<string>(type: "text", nullable: true),
                PayloadEncoding = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ExtensionAttributesJson = table.Column<string>(type: "text", nullable: true),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                WorkflowCorrelationId = table.Column<Guid>(type: "uuid", nullable: true),
                ProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ConsumeAttempts = table.Column<int>(type: "integer", nullable: false),
                LastConsumeAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                NextConsumeAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastConsumeError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                PoisonedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ClaimedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ClaimedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_transport_messages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "integration_event_inbox_duplicates",
            schema: "messaging",
            columns: table => new
            {
                Scope = table.Column<string>(type: "character varying(200)", nullable: false),
                Key = table.Column<string>(type: "character varying(255)", nullable: false),
                ConsumerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                EventId = table.Column<Guid>(type: "uuid", nullable: false),
                DuplicateCount = table.Column<int>(type: "integer", nullable: false),
                LastObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_integration_event_inbox_duplicates", x => new { x.Scope, x.Key });
                table.ForeignKey(
                    name: "FK_integration_event_inbox_duplicates_idempotency_keys_Scope_K~",
                    columns: x => new { x.Scope, x.Key },
                    principalSchema: "messaging",
                    principalTable: "idempotency_keys",
                    principalColumns: new[] { "Scope", "Key" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PublicContentVariants",
            columns: table => new
            {
                Language = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: false),
                PublicContentId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                SeoTitle = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                MetaDescription = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ShareSummary = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                RequiresHumanReview = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublicContentVariants", x => new { x.PublicContentId, x.Language });
                table.ForeignKey(
                    name: "FK_PublicContentVariants_PublicContent_PublicContentId",
                    column: x => x.PublicContentId,
                    principalTable: "PublicContent",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PublicMediaImageAccessibilityTexts",
            columns: table => new
            {
                Language = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: false),
                PublicMediaImageId = table.Column<Guid>(type: "uuid", nullable: false),
                AltText = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Caption = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                IsDecorative = table.Column<bool>(type: "boolean", nullable: false),
                RequiresHumanReview = table.Column<bool>(type: "boolean", nullable: false),
                IsAiGenerated = table.Column<bool>(type: "boolean", nullable: false),
                PendingDraftCreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublicMediaImageAccessibilityTexts", x => new { x.PublicMediaImageId, x.Language });
                table.ForeignKey(
                    name: "FK_PublicMediaImageAccessibilityTexts_PublicMediaImages_Public~",
                    column: x => x.PublicMediaImageId,
                    principalTable: "PublicMediaImages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PublicMediaImageResponsiveVariants",
            columns: table => new
            {
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                PublicMediaImageId = table.Column<Guid>(type: "uuid", nullable: false),
                ObjectKey = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                Width = table.Column<int>(type: "integer", nullable: false),
                Height = table.Column<int>(type: "integer", nullable: false),
                ContentType = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                FileSizeBytes = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublicMediaImageResponsiveVariants", x => new { x.PublicMediaImageId, x.SortOrder });
                table.ForeignKey(
                    name: "FK_PublicMediaImageResponsiveVariants_PublicMediaImages_Public~",
                    column: x => x.PublicMediaImageId,
                    principalTable: "PublicMediaImages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PublicMediaImageTourLinks",
            columns: table => new
            {
                CatalogTourId = table.Column<Guid>(type: "uuid", nullable: false),
                PublicMediaImageId = table.Column<Guid>(type: "uuid", nullable: false),
                DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                IsCover = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublicMediaImageTourLinks", x => new { x.PublicMediaImageId, x.CatalogTourId });
                table.ForeignKey(
                    name: "FK_PublicMediaImageTourLinks_PublicMediaImages_PublicMediaImag~",
                    column: x => x.PublicMediaImageId,
                    principalTable: "PublicMediaImages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CatalogGalleryPlacementIntents_CatalogTourId_Sequence",
            table: "CatalogGalleryPlacementIntents",
            columns: new[] { "CatalogTourId", "Sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CatalogTourReadModels_AdminTourId",
            table: "CatalogTourReadModels",
            column: "AdminTourId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CatalogTourReadModels_Slug",
            table: "CatalogTourReadModels",
            column: "Slug");

        migrationBuilder.CreateIndex(
            name: "IX_CatalogTourStreams_Slug",
            table: "CatalogTourStreams",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_gallery_access_audit_WorkflowCorrelationId_OccurredAtUtc",
            schema: "operations",
            table: "gallery_access_audit",
            columns: new[] { "WorkflowCorrelationId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_idempotency_keys_RetentionOwner",
            schema: "messaging",
            table: "idempotency_keys",
            column: "RetentionOwner");

        migrationBuilder.CreateIndex(
            name: "IX_integration_event_inbox_duplicates_ConsumerName_EventId",
            schema: "messaging",
            table: "integration_event_inbox_duplicates",
            columns: new[] { "ConsumerName", "EventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_integration_event_inbox_duplicates_ConsumerName_LastObserve~",
            schema: "messaging",
            table: "integration_event_inbox_duplicates",
            columns: new[] { "ConsumerName", "LastObservedAt", "EventId" },
            descending: new[] { false, true, true });

        migrationBuilder.CreateIndex(
            name: "IX_outbox_messages_EventId",
            schema: "messaging",
            table: "outbox_messages",
            column: "EventId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_outbox_messages_PublishedAt_EnqueuedAt",
            schema: "messaging",
            table: "outbox_messages",
            columns: new[] { "PublishedAt", "EnqueuedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_outbox_messages_PublishedAt_NextPublishAttemptAt_EnqueuedAt",
            schema: "messaging",
            table: "outbox_messages",
            columns: new[] { "PublishedAt", "NextPublishAttemptAt", "EnqueuedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_outbox_messages_WorkflowCorrelationId_EnqueuedAt_Id",
            schema: "messaging",
            table: "outbox_messages",
            columns: new[] { "WorkflowCorrelationId", "EnqueuedAt", "Id" },
            descending: new[] { false, true, true });

        migrationBuilder.CreateIndex(
            name: "IX_PhotoCreditAuditRecords_ImageId_OccurredAt_Id",
            table: "PhotoCreditAuditRecords",
            columns: new[] { "ImageId", "OccurredAt", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_PhotoCredits_Status",
            table: "PhotoCredits",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_PublicContent_Key",
            table: "PublicContent",
            column: "Key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PublicMediaImages_UploadFingerprint",
            table: "PublicMediaImages",
            column: "UploadFingerprint",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UX_PublicMediaImageTourLinks_CatalogTourId_Cover",
            table: "PublicMediaImageTourLinks",
            column: "CatalogTourId",
            unique: true,
            filter: "\"IsCover\" = TRUE");

        migrationBuilder.CreateIndex(
            name: "UX_PublicMediaImageTourLinks_CatalogTourId_DisplayOrder",
            table: "PublicMediaImageTourLinks",
            columns: new[] { "CatalogTourId", "DisplayOrder" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_transport_messages_ConsumerName_EventId",
            schema: "messaging",
            table: "transport_messages",
            columns: new[] { "ConsumerName", "EventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_transport_messages_ConsumerName_PoisonedAt",
            schema: "messaging",
            table: "transport_messages",
            columns: new[] { "ConsumerName", "PoisonedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_transport_messages_ConsumerName_ProcessedAt_NextConsumeAtte~",
            schema: "messaging",
            table: "transport_messages",
            columns: new[] { "ConsumerName", "ProcessedAt", "NextConsumeAttemptAt", "ReceivedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_transport_messages_ConsumerName_WorkflowCorrelationId_Recei~",
            schema: "messaging",
            table: "transport_messages",
            columns: new[] { "ConsumerName", "WorkflowCorrelationId", "ReceivedAt", "Id" },
            descending: new[] { false, false, true, true });

        CatalogSchemaSql.Apply(migrationBuilder);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        CatalogSchemaSql.Revert(migrationBuilder);

        migrationBuilder.DropTable(
            name: "CatalogGalleryPlacementIntents");

        migrationBuilder.DropTable(
            name: "CatalogTourReadModels");

        migrationBuilder.DropTable(
            name: "CatalogTourRetirements");

        migrationBuilder.DropTable(
            name: "CatalogTourStreams");

        migrationBuilder.DropTable(
            name: "gallery_access_audit",
            schema: "operations");

        migrationBuilder.DropTable(
            name: "integration_event_inbox_duplicates",
            schema: "messaging");

        migrationBuilder.DropTable(
            name: "outbox_messages",
            schema: "messaging");

        migrationBuilder.DropTable(
            name: "PhotoCreditAuditRecords");

        migrationBuilder.DropTable(
            name: "PhotoCredits");

        migrationBuilder.DropTable(
            name: "PublicContentVariants");

        migrationBuilder.DropTable(
            name: "PublicMediaImageAccessibilityTexts");

        migrationBuilder.DropTable(
            name: "PublicMediaImageResponsiveVariants");

        migrationBuilder.DropTable(
            name: "PublicMediaImageTourLinks");

        migrationBuilder.DropTable(
            name: "transport_messages",
            schema: "messaging");

        migrationBuilder.DropTable(
            name: "idempotency_keys",
            schema: "messaging");

        migrationBuilder.DropTable(
            name: "PublicContent");

        migrationBuilder.DropTable(
            name: "PublicMediaImages");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");
    }
}
