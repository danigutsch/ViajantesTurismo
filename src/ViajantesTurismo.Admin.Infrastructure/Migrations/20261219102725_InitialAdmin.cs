using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261219102725_InitialAdmin : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "document_maintenance");

        migrationBuilder.EnsureSchema(
            name: "staff");

        migrationBuilder.EnsureSchema(
            name: "public");

        migrationBuilder.EnsureSchema(
            name: "disposition_history");

        migrationBuilder.EnsureSchema(
            name: "disposition_hold");

        migrationBuilder.EnsureSchema(
            name: "messaging");

        migrationBuilder.EnsureSchema(
            name: "branding_projection");

        migrationBuilder.EnsureSchema(
            name: "document_workflow");

        migrationBuilder.EnsureSchema(
            name: "operations");

        migrationBuilder.EnsureSchema(
            name: "privacy");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:citext", ",,")
            .Annotation("Npgsql:PostgresExtension:unaccent", ",,");

        migrationBuilder.CreateTable(
            name: "control_audit",
            schema: "document_maintenance",
            columns: table => new
            {
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Job = table.Column<string>(type: "text", nullable: false),
                Action = table.Column<string>(type: "text", nullable: false),
                FailedRunId = table.Column<Guid>(type: "uuid", nullable: true),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Reason = table.Column<string>(type: "text", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_control_audit", x => x.RequestId);
            });

        migrationBuilder.CreateTable(
            name: "Customers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                AnonymizedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Customers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "directory",
            schema: "staff",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_directory", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "directory_audit",
            schema: "staff",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MemberId = table.Column<Guid>(type: "uuid", nullable: false),
                Change = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ActiveStaffCount = table.Column<int>(type: "integer", nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                DeactivationReason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_directory_audit", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DocumentAuditPurgeRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                CorrelationId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                PurgedCount = table.Column<int>(type: "integer", nullable: false),
                HeldCount = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                RetentionCutoffUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Outcome = table.Column<string>(type: "text", nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DocumentAuditPurgeRecords", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DocumentAuditRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                DocumentId = table.Column<Guid>(type: "uuid", nullable: true),
                BookingId = table.Column<Guid>(type: "uuid", nullable: true),
                TourId = table.Column<Guid>(type: "uuid", nullable: true),
                DocumentRevision = table.Column<int>(type: "integer", nullable: true),
                Operation = table.Column<string>(type: "text", nullable: false),
                Outcome = table.Column<string>(type: "text", nullable: false),
                ReasonCode = table.Column<string>(type: "text", nullable: false),
                CorrelationId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                HoldId = table.Column<Guid>(type: "uuid", nullable: true),
                HoldBasis = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                RetentionExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                DocumentLineageId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DocumentAuditRecords", x => x.Id);
                table.CheckConstraint("CK_DocumentAuditRecords_DocumentLineageStamped", "\"DocumentId\" IS NULL OR \"DocumentLineageId\" IS NOT NULL");
            });

        migrationBuilder.CreateTable(
            name: "DocumentRetentionPurgeRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                PurgedCount = table.Column<int>(type: "integer", nullable: false),
                HeldCount = table.Column<int>(type: "integer", nullable: false),
                Outcome = table.Column<string>(type: "text", nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DocumentRetentionPurgeRecords", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "entries",
            schema: "disposition_history",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                DocumentLineageId = table.Column<Guid>(type: "uuid", nullable: true),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                HoldBasis = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                PurposeCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                AuthorityReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ReasonCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                EffectiveFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReviewDueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                IdempotencyScope = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                IdempotencyKey = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                ReleaseRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                ActiveStaffCount = table.Column<int>(type: "integer", nullable: true),
                ContentSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                SubjectCustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                SubjectRequestKind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                VerificationMethod = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_entries", x => x.Id);
                table.CheckConstraint("CK_entries_HoldChangeAttributed", "\"Kind\" NOT IN ('HoldPlaced', 'HoldReleased') OR (\"DocumentLineageId\" IS NOT NULL AND \"ActorId\" IS NOT NULL\n    AND (\"Kind\" <> 'HoldReleased' OR \"ReasonCode\" IS NOT NULL))");
                table.CheckConstraint("CK_entries_HoldPlacementComplete", "\"Kind\" <> 'HoldPlaced' OR (\"HoldBasis\" IS NOT NULL AND \"PurposeCode\" IS NOT NULL AND \"AuthorityReference\" IS NOT NULL\n    AND \"EffectiveFrom\" IS NOT NULL AND \"ReviewDueAt\" IS NOT NULL)");
                table.CheckConstraint("CK_entries_HoldReleaseRequestNamed", "\"Kind\" NOT IN ('HoldReleaseProposed', 'HoldReleaseWithdrawn') OR (\"DocumentLineageId\" IS NOT NULL AND \"ActorId\" IS NOT NULL AND \"ReleaseRequestId\" IS NOT NULL AND (\"Kind\" <> 'HoldReleaseProposed' OR (\"ReasonCode\" IS NOT NULL AND \"ActiveStaffCount\" IS NOT NULL)))");
                table.CheckConstraint("CK_entries_IdempotencyPurgeNamed", "\"Kind\" <> 'IdempotencyEntryPurged' OR (\"IdempotencyScope\" IS NOT NULL AND \"IdempotencyKey\" IS NOT NULL)");
                table.CheckConstraint("CK_entries_RevisionFinalizedNamed", "\"Kind\" <> 'RevisionFinalized' OR (\"DocumentLineageId\" IS NOT NULL AND \"ContentSha256\" IS NOT NULL AND \"ReasonCode\" IS NOT NULL)");
                table.CheckConstraint("CK_entries_SubjectRequestNamed", "\"Kind\" NOT IN ('SubjectRequestOpened', 'SubjectIdentityVerified', 'SubjectAccessExportDelivered', 'SubjectErasureRequested', 'SubjectErasureCompleted', 'SubjectErasureRefused', 'SubjectRequestRejected') OR (\"SubjectCustomerId\" IS NOT NULL AND \"SubjectRequestKind\" IS NOT NULL AND \"ActorId\" IS NOT NULL)");
            });

        migrationBuilder.CreateTable(
            name: "holds",
            schema: "disposition_hold",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Scope = table.Column<string>(type: "character varying(193)", maxLength: 193, nullable: false),
                Basis = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                PurposeCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                AuthorityReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                PlacedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                PlacedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                EffectiveFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReviewDueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReleasedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ReleasedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReleaseReasonCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_holds", x => x.Id);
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
            name: "inbox_messages",
            schema: "branding_projection",
            columns: table => new
            {
                EventId = table.Column<Guid>(type: "uuid", nullable: false),
                SourceEpoch = table.Column<Guid>(type: "uuid", nullable: false),
                SourceRevision = table.Column<long>(type: "bigint", nullable: false),
                Outcome = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ReasonCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_inbox_messages", x => x.EventId);
            });

        migrationBuilder.CreateTable(
            name: "lineages",
            schema: "document_workflow",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                HighestRevision = table.Column<int>(type: "integer", nullable: false),
                HighestFinalizedRevision = table.Column<int>(type: "integer", nullable: false),
                RegenerationRequiredRevisionId = table.Column<Guid>(type: "uuid", nullable: true),
                Version = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_lineages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "messaging_control_audit",
            schema: "operations",
            columns: table => new
            {
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                EventId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReleasedFailureAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_messaging_control_audit", x => x.RequestId);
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
            name: "PaymentAccounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                Revision = table.Column<int>(type: "integer", nullable: false),
                ProtectedState = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentAccounts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PaymentAudits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Sequence = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                ResourceId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<long>(type: "bigint", nullable: false),
                ActorId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Operation = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Reason = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                SelfApproved = table.Column<bool>(type: "boolean", nullable: false),
                ActiveStaffCount = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentAudits", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "recovery",
            schema: "branding_projection",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Reason = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                AuthorizedEventId = table.Column<Guid>(type: "uuid", nullable: true),
                AuthorizedEpoch = table.Column<Guid>(type: "uuid", nullable: true),
                AuthorizedRevision = table.Column<long>(type: "bigint", nullable: true),
                AuthorizationReason = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                IncidentReference = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                AuthorizedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                AuthorizedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_recovery", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "recovery_actions",
            schema: "branding_projection",
            columns: table => new
            {
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Reason = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IncidentReference = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ExpectedEpoch = table.Column<Guid>(type: "uuid", nullable: true),
                ExpectedRevision = table.Column<long>(type: "bigint", nullable: true),
                EventId = table.Column<Guid>(type: "uuid", nullable: true),
                TargetEpoch = table.Column<Guid>(type: "uuid", nullable: true),
                TargetRevision = table.Column<long>(type: "bigint", nullable: true),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_recovery_actions", x => x.RequestId);
            });

        migrationBuilder.CreateTable(
            name: "recovery_audit",
            schema: "branding_projection",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                OldEpoch = table.Column<Guid>(type: "uuid", nullable: true),
                OldRevision = table.Column<long>(type: "bigint", nullable: true),
                NewEpoch = table.Column<Guid>(type: "uuid", nullable: false),
                NewRevision = table.Column<long>(type: "bigint", nullable: false),
                EventId = table.Column<Guid>(type: "uuid", nullable: false),
                Reason = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IncidentReference = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Actor = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_recovery_audit", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "release_requests",
            schema: "disposition_hold",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                HoldId = table.Column<Guid>(type: "uuid", nullable: false),
                DocumentLineageId = table.Column<Guid>(type: "uuid", nullable: false),
                ProposedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ReasonCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProposedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RequestActiveStaffCount = table.Column<int>(type: "integer", nullable: false),
                ApprovedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ApprovalActiveStaffCount = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_release_requests", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "settings",
            schema: "branding_projection",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SourceEpoch = table.Column<Guid>(type: "uuid", nullable: false),
                SourceRevision = table.Column<long>(type: "bigint", nullable: false),
                BrandName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                PrimaryColor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                AccentColor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                BackgroundColor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                TextColor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                HeadingFontFamily = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                BodyFontFamily = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                LogoUri = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                LogoSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                LogoContentType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                LogoContent = table.Column<byte[]>(type: "bytea", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_settings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "subject_request_audit",
            schema: "privacy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CaseId = table.Column<Guid>(type: "uuid", nullable: false),
                Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ActiveStaffCount = table.Column<int>(type: "integer", nullable: true),
                VerificationMethod = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                RefusalReason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ErasedRecordCount = table.Column<int>(type: "integer", nullable: true),
                RetainedRecordCount = table.Column<int>(type: "integer", nullable: true),
                OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subject_request_audit", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "subject_requests",
            schema: "privacy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                SubjectCustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                CaseReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                OpenedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                OpenedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                VerificationMethod = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                VerificationReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                VerifiedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                VerifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ExportDeliveryCount = table.Column<int>(type: "integer", nullable: false),
                LastExportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ErasureRequestedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ErasureRequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ErasureRequestActiveStaffCount = table.Column<int>(type: "integer", nullable: true),
                ErasureApprovedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ErasureApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ErasureApprovalActiveStaffCount = table.Column<int>(type: "integer", nullable: true),
                RefusalReason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ErasedDraftRevisionCount = table.Column<int>(type: "integer", nullable: true),
                RetainedFinalizedRevisionCount = table.Column<int>(type: "integer", nullable: true),
                CustomerAnonymized = table.Column<bool>(type: "boolean", nullable: true),
                ErasedBookingNoteCount = table.Column<int>(type: "integer", nullable: true),
                RestrictedFinancialRecordCount = table.Column<int>(type: "integer", nullable: true),
                RejectionReasonCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ClosedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subject_requests", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TourRetirementAuditRecords",
            columns: table => new
            {
                RetirementId = table.Column<Guid>(type: "uuid", nullable: false),
                TourId = table.Column<Guid>(type: "uuid", nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Outcome = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TourRetirementAuditRecords", x => x.RetirementId);
            });

        migrationBuilder.CreateTable(
            name: "Tours",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                Identifier = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                Price = table.Column<decimal>(type: "numeric", nullable: false),
                SingleRoomSupplementPrice = table.Column<decimal>(type: "numeric", nullable: false),
                RegularBikePrice = table.Column<decimal>(type: "numeric", nullable: false),
                EBikePrice = table.Column<decimal>(type: "numeric", nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                MinCustomers = table.Column<int>(type: "integer", nullable: false),
                MaxCustomers = table.Column<int>(type: "integer", nullable: false),
                RetirementId = table.Column<Guid>(type: "uuid", nullable: true),
                RetiredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CatalogRetirementAppliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                IncludedServices = table.Column<string[]>(type: "text[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tours", x => x.Id);
                table.CheckConstraint("CK_Tours_RetirementState", "(\"RetirementId\" IS NULL) = (\"RetiredAt\" IS NULL)\nAND (\"CatalogRetirementAppliedAt\" IS NULL OR \"RetirementId\" IS NOT NULL)");
            });

        migrationBuilder.CreateTable(
            name: "TourSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                DefaultCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TourSettings", x => x.Id);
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
            name: "watermarks",
            schema: "disposition_history",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CompleteThrough = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RecordedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_watermarks", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CustomerAccommodationPreferences",
            columns: table => new
            {
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                RoomType = table.Column<int>(type: "integer", nullable: false),
                BedType = table.Column<int>(type: "integer", nullable: false),
                CompanionId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerAccommodationPreferences", x => x.CustomerId);
                table.ForeignKey(
                    name: "FK_CustomerAccommodationPreferences_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerAddress",
            columns: table => new
            {
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Street = table.Column<string>(type: "text", nullable: false),
                Complement = table.Column<string>(type: "text", nullable: true),
                Neighborhood = table.Column<string>(type: "text", nullable: false),
                PostalCode = table.Column<string>(type: "text", nullable: false),
                City = table.Column<string>(type: "text", nullable: false),
                State = table.Column<string>(type: "text", nullable: false),
                Country = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerAddress", x => x.CustomerId);
                table.ForeignKey(
                    name: "FK_CustomerAddress_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerContactInfo",
            columns: table => new
            {
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "citext", nullable: false),
                Mobile = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Instagram = table.Column<string>(type: "text", nullable: true),
                Facebook = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerContactInfo", x => x.CustomerId);
                table.ForeignKey(
                    name: "FK_CustomerContactInfo_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerEmergencyContact",
            columns: table => new
            {
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Mobile = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerEmergencyContact", x => x.CustomerId);
                table.ForeignKey(
                    name: "FK_CustomerEmergencyContact_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerIdentificationInfo",
            columns: table => new
            {
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                NationalId = table.Column<string>(type: "text", nullable: false),
                IdNationality = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerIdentificationInfo", x => x.CustomerId);
                table.ForeignKey(
                    name: "FK_CustomerIdentificationInfo_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerMedicalInfo",
            columns: table => new
            {
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Allergies = table.Column<string>(type: "text", nullable: true),
                AdditionalInfo = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerMedicalInfo", x => x.CustomerId);
                table.ForeignKey(
                    name: "FK_CustomerMedicalInfo_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerPersonalInfo",
            columns: table => new
            {
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                FirstName = table.Column<string>(type: "text", nullable: false),
                LastName = table.Column<string>(type: "text", nullable: false),
                Gender = table.Column<string>(type: "text", nullable: false),
                BirthDate = table.Column<DateOnly>(type: "date", nullable: false),
                Nationality = table.Column<string>(type: "text", nullable: false),
                Occupation = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerPersonalInfo", x => x.CustomerId);
                table.ForeignKey(
                    name: "FK_CustomerPersonalInfo_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerPhysicalInfo",
            columns: table => new
            {
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                WeightKg = table.Column<decimal>(type: "numeric", nullable: false),
                HeightCentimeters = table.Column<int>(type: "integer", nullable: false),
                BikeType = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerPhysicalInfo", x => x.CustomerId);
                table.ForeignKey(
                    name: "FK_CustomerPhysicalInfo_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "members",
            schema: "staff",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DirectoryId = table.Column<Guid>(type: "uuid", nullable: false),
                SubjectId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                RegisteredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DeactivatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_members", x => x.Id);
                table.ForeignKey(
                    name: "FK_members_directory_DirectoryId",
                    column: x => x.DirectoryId,
                    principalSchema: "staff",
                    principalTable: "directory",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "revisions",
            schema: "document_workflow",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LineageId = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                ReplacesRevisionId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                SourceVersion = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TemplateId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TemplateVersion = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RetentionExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FinalizedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ArtifactReference = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                ArtifactName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ArtifactLength = table.Column<int>(type: "integer", nullable: true),
                ArtifactSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ArtifactMediaType = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ArtifactRendererVersion = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ArtifactRetentionPolicyId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                VoidReason = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                PayloadVersion = table.Column<int>(type: "integer", nullable: false),
                Payload = table.Column<string>(type: "text", nullable: false),
                ActiveFinalized = table.Column<bool>(type: "boolean", nullable: true, computedColumnSql: "CASE WHEN \"Status\" = 'Finalized' THEN TRUE ELSE NULL END", stored: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_revisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_revisions_lineages_LineageId",
                    column: x => x.LineageId,
                    principalSchema: "document_workflow",
                    principalTable: "lineages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TravelDocuments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BookingId = table.Column<Guid>(type: "uuid", nullable: true),
                TourId = table.Column<Guid>(type: "uuid", nullable: true),
                Type = table.Column<string>(type: "text", nullable: false),
                Audience = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TravelDocuments", x => x.Id);
                table.CheckConstraint("CK_TravelDocuments_BookingOrTour", "(\"BookingId\" IS NULL) <> (\"TourId\" IS NULL)");
                table.ForeignKey(
                    name: "FK_TravelDocuments_lineages_Id",
                    column: x => x.Id,
                    principalSchema: "document_workflow",
                    principalTable: "lineages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Booking",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                TourId = table.Column<Guid>(type: "uuid", nullable: false),
                BasePrice = table.Column<decimal>(type: "numeric", nullable: false),
                RoomType = table.Column<string>(type: "text", nullable: false),
                RoomAdditionalCost = table.Column<decimal>(type: "numeric", nullable: false),
                PrincipalCustomer_CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                PrincipalCustomer_BikeType = table.Column<string>(type: "text", nullable: false),
                PrincipalCustomer_BikePrice = table.Column<decimal>(type: "numeric", nullable: false),
                CompanionCustomer_CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                CompanionCustomer_BikeType = table.Column<string>(type: "text", nullable: true),
                CompanionCustomer_BikePrice = table.Column<decimal>(type: "numeric", nullable: true),
                Discount_Type = table.Column<string>(type: "text", nullable: false),
                Discount_Amount = table.Column<decimal>(type: "numeric", nullable: false),
                Discount_Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                BookingDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Booking", x => x.Id);
                table.ForeignKey(
                    name: "FK_Booking_Tours_TourId",
                    column: x => x.TourId,
                    principalTable: "Tours",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DocumentArtifactBodies",
            schema: "public",
            columns: table => new
            {
                RevisionId = table.Column<Guid>(type: "uuid", nullable: false),
                Content = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DocumentArtifactBodies", x => x.RevisionId);
                table.CheckConstraint("CK_DocumentArtifactBodies_ContentLength", "octet_length(\"Content\") > 0");
                table.CheckConstraint("CK_DocumentArtifactBodies_MaxContentLength", "octet_length(\"Content\") <= 1048576");
                table.ForeignKey(
                    name: "FK_DocumentArtifactBodies_revisions_RevisionId",
                    column: x => x.RevisionId,
                    principalSchema: "document_workflow",
                    principalTable: "revisions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TravelDocumentRevisions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                TravelerCustomerIds = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                BrandingSourceRevision = table.Column<long>(type: "bigint", nullable: false),
                RequiresManualReview = table.Column<bool>(type: "boolean", nullable: false),
                ManualReviewReasons = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TravelDocumentRevisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_TravelDocumentRevisions_TravelDocuments_DocumentId",
                    column: x => x.DocumentId,
                    principalTable: "TravelDocuments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TravelDocumentRevisions_revisions_Id",
                    column: x => x.Id,
                    principalSchema: "document_workflow",
                    principalTable: "revisions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "BookingPaymentHistories",
            columns: table => new
            {
                BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                ProtectedState = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BookingPaymentHistories", x => x.BookingId);
                table.ForeignKey(
                    name: "FK_BookingPaymentHistories_Booking_BookingId",
                    column: x => x.BookingId,
                    principalTable: "Booking",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PaymentInstructionSnapshots",
            columns: table => new
            {
                DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                AccountRevisionId = table.Column<Guid>(type: "uuid", nullable: false),
                Revision = table.Column<int>(type: "integer", nullable: false),
                ProtectedSnapshot = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentInstructionSnapshots", x => x.DocumentId);
                table.ForeignKey(
                    name: "FK_PaymentInstructionSnapshots_Booking_BookingId",
                    column: x => x.BookingId,
                    principalTable: "Booking",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PaymentInstructionSnapshots_PaymentAccounts_AccountId",
                    column: x => x.AccountId,
                    principalTable: "PaymentAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PaymentInstructionSnapshots_TravelDocumentRevisions_Documen~",
                    column: x => x.DocumentId,
                    principalTable: "TravelDocumentRevisions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Booking_TourId",
            table: "Booking",
            column: "TourId");

        migrationBuilder.CreateIndex(
            name: "UX_CustomerContactInfo_Email",
            table: "CustomerContactInfo",
            column: "Email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_directory_audit_MemberId_OccurredAtUtc",
            schema: "staff",
            table: "directory_audit",
            columns: new[] { "MemberId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_DocumentAuditRecords_DocumentLineageId",
            table: "DocumentAuditRecords",
            column: "DocumentLineageId");

        migrationBuilder.CreateIndex(
            name: "IX_DocumentAuditRecords_RetentionExpiresAt",
            table: "DocumentAuditRecords",
            column: "RetentionExpiresAt");

        migrationBuilder.CreateIndex(
            name: "IX_entries_OccurredAt",
            schema: "disposition_history",
            table: "entries",
            column: "OccurredAt");

        migrationBuilder.CreateIndex(
            name: "IX_holds_Scope",
            schema: "disposition_hold",
            table: "holds",
            column: "Scope");

        migrationBuilder.CreateIndex(
            name: "IX_idempotency_keys_RetentionOwner",
            schema: "messaging",
            table: "idempotency_keys",
            column: "RetentionOwner");

        migrationBuilder.CreateIndex(
            name: "IX_inbox_messages_Outcome",
            schema: "branding_projection",
            table: "inbox_messages",
            column: "Outcome");

        migrationBuilder.CreateIndex(
            name: "IX_members_DirectoryId",
            schema: "staff",
            table: "members",
            column: "DirectoryId");

        migrationBuilder.CreateIndex(
            name: "IX_members_IsActive",
            schema: "staff",
            table: "members",
            column: "IsActive");

        migrationBuilder.CreateIndex(
            name: "IX_members_SubjectId",
            schema: "staff",
            table: "members",
            column: "SubjectId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_messaging_control_audit_EventId_OccurredAtUtc",
            schema: "operations",
            table: "messaging_control_audit",
            columns: new[] { "EventId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_messaging_control_audit_EventId_ReleasedFailureAt",
            schema: "operations",
            table: "messaging_control_audit",
            columns: new[] { "EventId", "ReleasedFailureAt" },
            unique: true);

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
            name: "IX_PaymentAudits_ResourceId_OccurredAt",
            table: "PaymentAudits",
            columns: new[] { "ResourceId", "OccurredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_PaymentAudits_Sequence",
            table: "PaymentAudits",
            column: "Sequence",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PaymentAudits_TargetId_Sequence",
            table: "PaymentAudits",
            columns: new[] { "TargetId", "Sequence" });

        migrationBuilder.CreateIndex(
            name: "IX_PaymentInstructionSnapshots_AccountId",
            table: "PaymentInstructionSnapshots",
            column: "AccountId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentInstructionSnapshots_BookingId",
            table: "PaymentInstructionSnapshots",
            column: "BookingId");

        migrationBuilder.CreateIndex(
            name: "IX_recovery_audit_Kind_OldEpoch",
            schema: "branding_projection",
            table: "recovery_audit",
            columns: new[] { "Kind", "OldEpoch" });

        migrationBuilder.CreateIndex(
            name: "IX_release_requests_DocumentLineageId",
            schema: "disposition_hold",
            table: "release_requests",
            column: "DocumentLineageId");

        migrationBuilder.CreateIndex(
            name: "IX_release_requests_HoldId",
            schema: "disposition_hold",
            table: "release_requests",
            column: "HoldId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_revisions_LineageId_Number",
            schema: "document_workflow",
            table: "revisions",
            columns: new[] { "LineageId", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_revisions_ReplacesRevisionId",
            schema: "document_workflow",
            table: "revisions",
            column: "ReplacesRevisionId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_revisions_RetentionExpiresAt",
            schema: "document_workflow",
            table: "revisions",
            column: "RetentionExpiresAt",
            filter: "\"FinalizedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_subject_request_audit_CaseId_OccurredAtUtc",
            schema: "privacy",
            table: "subject_request_audit",
            columns: new[] { "CaseId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_subject_requests_OpenedAt",
            schema: "privacy",
            table: "subject_requests",
            column: "OpenedAt");

        migrationBuilder.CreateIndex(
            name: "IX_subject_requests_SubjectCustomerId",
            schema: "privacy",
            table: "subject_requests",
            column: "SubjectCustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_TourRetirementAuditRecords_TourId",
            table: "TourRetirementAuditRecords",
            column: "TourId");

        migrationBuilder.CreateIndex(
            name: "IX_Tours_Identifier",
            table: "Tours",
            column: "Identifier",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Tours_RetirementId",
            table: "Tours",
            column: "RetirementId",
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

        migrationBuilder.CreateIndex(
            name: "IX_TravelDocumentRevisions_DocumentId",
            table: "TravelDocumentRevisions",
            column: "DocumentId");

        migrationBuilder.CreateIndex(
            name: "UX_TravelDocuments_BookingId_Type",
            table: "TravelDocuments",
            columns: new[] { "BookingId", "Type" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UX_TravelDocuments_TourId_Type",
            table: "TravelDocuments",
            columns: new[] { "TourId", "Type" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_watermarks_CompleteThrough",
            schema: "disposition_history",
            table: "watermarks",
            column: "CompleteThrough");

        AdminSchemaSql.Apply(migrationBuilder);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        AdminSchemaSql.Revert(migrationBuilder);

        migrationBuilder.DropTable(
            name: "BookingPaymentHistories");

        migrationBuilder.DropTable(
            name: "control_audit",
            schema: "document_maintenance");

        migrationBuilder.DropTable(
            name: "CustomerAccommodationPreferences");

        migrationBuilder.DropTable(
            name: "CustomerAddress");

        migrationBuilder.DropTable(
            name: "CustomerContactInfo");

        migrationBuilder.DropTable(
            name: "CustomerEmergencyContact");

        migrationBuilder.DropTable(
            name: "CustomerIdentificationInfo");

        migrationBuilder.DropTable(
            name: "CustomerMedicalInfo");

        migrationBuilder.DropTable(
            name: "CustomerPersonalInfo");

        migrationBuilder.DropTable(
            name: "CustomerPhysicalInfo");

        migrationBuilder.DropTable(
            name: "directory_audit",
            schema: "staff");

        migrationBuilder.DropTable(
            name: "DocumentArtifactBodies",
            schema: "public");

        migrationBuilder.DropTable(
            name: "DocumentAuditPurgeRecords");

        migrationBuilder.DropTable(
            name: "DocumentAuditRecords");

        migrationBuilder.DropTable(
            name: "DocumentRetentionPurgeRecords");

        migrationBuilder.DropTable(
            name: "entries",
            schema: "disposition_history");

        migrationBuilder.DropTable(
            name: "holds",
            schema: "disposition_hold");

        migrationBuilder.DropTable(
            name: "idempotency_keys",
            schema: "messaging");

        migrationBuilder.DropTable(
            name: "inbox_messages",
            schema: "branding_projection");

        migrationBuilder.DropTable(
            name: "members",
            schema: "staff");

        migrationBuilder.DropTable(
            name: "messaging_control_audit",
            schema: "operations");

        migrationBuilder.DropTable(
            name: "outbox_messages",
            schema: "messaging");

        migrationBuilder.DropTable(
            name: "PaymentAudits");

        migrationBuilder.DropTable(
            name: "PaymentInstructionSnapshots");

        migrationBuilder.DropTable(
            name: "recovery",
            schema: "branding_projection");

        migrationBuilder.DropTable(
            name: "recovery_actions",
            schema: "branding_projection");

        migrationBuilder.DropTable(
            name: "recovery_audit",
            schema: "branding_projection");

        migrationBuilder.DropTable(
            name: "release_requests",
            schema: "disposition_hold");

        migrationBuilder.DropTable(
            name: "settings",
            schema: "branding_projection");

        migrationBuilder.DropTable(
            name: "subject_request_audit",
            schema: "privacy");

        migrationBuilder.DropTable(
            name: "subject_requests",
            schema: "privacy");

        migrationBuilder.DropTable(
            name: "TourRetirementAuditRecords");

        migrationBuilder.DropTable(
            name: "TourSettings");

        migrationBuilder.DropTable(
            name: "transport_messages",
            schema: "messaging");

        migrationBuilder.DropTable(
            name: "watermarks",
            schema: "disposition_history");

        migrationBuilder.DropTable(
            name: "Customers");

        migrationBuilder.DropTable(
            name: "directory",
            schema: "staff");

        migrationBuilder.DropTable(
            name: "Booking");

        migrationBuilder.DropTable(
            name: "PaymentAccounts");

        migrationBuilder.DropTable(
            name: "TravelDocumentRevisions");

        migrationBuilder.DropTable(
            name: "Tours");

        migrationBuilder.DropTable(
            name: "TravelDocuments");

        migrationBuilder.DropTable(
            name: "revisions",
            schema: "document_workflow");

        migrationBuilder.DropTable(
            name: "lineages",
            schema: "document_workflow");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:citext", ",,")
            .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");
    }
}
