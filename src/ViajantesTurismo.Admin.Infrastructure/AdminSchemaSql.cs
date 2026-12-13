using Microsoft.EntityFrameworkCore.Migrations;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>
/// Holds the Admin DDL that the EF Core model cannot express. <c>InitialAdmin</c> calls <see cref="Apply" /> at the end of
/// <c>Up</c> and <see cref="Revert" /> at the start of <c>Down</c>.
/// </summary>
internal static class AdminSchemaSql
{
    /// <summary>
    /// The scheduler relations that <c>PostgreSqlJobScheduler.CreateSchemaSql</c> creates in the
    /// <c>document_maintenance</c> schema. The provider owns them; a test keeps this copy equal to the provider output.
    /// </summary>
    internal const string DocumentMaintenanceScheduler = """
        CREATE TABLE IF NOT EXISTS "document_maintenance".scheduler_jobs (
            job_name text COLLATE pg_catalog."C" PRIMARY KEY,
            next_due_at timestamptz NULL,
            fixed_delay_microseconds bigint NULL CHECK (fixed_delay_microseconds > 0),
            paused boolean NOT NULL DEFAULT false,
            CHECK (pg_catalog.length(job_name) BETWEEN 1 AND 128)
        );
        CREATE TABLE IF NOT EXISTS "document_maintenance".scheduler_executions (
            run_id uuid PRIMARY KEY,
            job_name text COLLATE pg_catalog."C" NOT NULL REFERENCES "document_maintenance".scheduler_jobs(job_name),
            kind integer NOT NULL CHECK (kind IN (0, 1, 2)),
            available_at timestamptz NOT NULL,
            scheduled_for timestamptz NULL,
            retry_of uuid NULL,
            started_at timestamptz NULL,
            observed_until timestamptz NULL,
            lease_fence uuid NULL,
            finished_at timestamptz NULL,
            outcome integer NULL CHECK (outcome IN (2, 3, 4, 5, 6)),
            retry_at timestamptz NULL,
            CHECK ((kind = 0) = (scheduled_for IS NOT NULL)),
            CHECK ((kind = 2) = (retry_of IS NOT NULL)),
            CHECK ((started_at IS NULL) = (observed_until IS NULL)),
            CHECK ((started_at IS NOT NULL AND outcome IS NULL) = (lease_fence IS NOT NULL)),
            CHECK ((finished_at IS NULL) = (outcome IS NULL)),
            CHECK (finished_at IS NULL OR started_at IS NOT NULL),
            CHECK (COALESCE(outcome = 5, false) = (retry_at IS NOT NULL))
        );
        CREATE UNIQUE INDEX IF NOT EXISTS scheduler_executions_running_job
            ON "document_maintenance".scheduler_executions(job_name) WHERE started_at IS NOT NULL AND outcome IS NULL;
        CREATE INDEX IF NOT EXISTS scheduler_executions_ready
            ON "document_maintenance".scheduler_executions(job_name, (started_at IS NOT NULL) DESC, available_at, run_id) WHERE outcome IS NULL;
        CREATE INDEX IF NOT EXISTS scheduler_executions_history
            ON "document_maintenance".scheduler_executions(job_name, started_at DESC, run_id DESC) WHERE started_at IS NOT NULL;
        CREATE INDEX IF NOT EXISTS scheduler_jobs_due
            ON "document_maintenance".scheduler_jobs(next_due_at, job_name) WHERE NOT paused;
        """;

    // Customer email uniqueness relies on citext comparisons, which follow the database LC_CTYPE.
    private const string RequireSupportedCharacterClassification = """
        DO $$
        BEGIN
            IF (SELECT datctype FROM pg_database WHERE datname = current_database())
                NOT IN ('C.UTF-8', 'C.utf8', 'en_US.UTF-8', 'en_US.utf8') THEN
                RAISE EXCEPTION 'Unsupported PostgreSQL LC_CTYPE for customer email uniqueness.';
            END IF;
        END;
        $$;
        """;

    // EF Core cannot declare a deferrable unique constraint, and the constraint needs the generated column.
    private const string SingleActiveFinalizedRevision = """
        ALTER TABLE document_workflow.revisions
        ADD COLUMN "ActiveFinalized" boolean
        GENERATED ALWAYS AS (
            CASE WHEN "Status" = 'Finalized' THEN TRUE ELSE NULL END
        ) STORED;

        ALTER TABLE document_workflow.revisions
        ADD CONSTRAINT "UQ_revisions_ActiveFinalizedLineage"
        UNIQUE ("LineageId", "ActiveFinalized")
        DEFERRABLE INITIALLY DEFERRED;
        """;

    // FOR SHARE reads the committed status of the booking and keeps it until the document is stored. A booking is not a part of the
    // document, so no version of the document can tell that the booking was cancelled in between.
    private const string BookingEligibility = """
        CREATE FUNCTION public."EnforceTravelDocumentBookingEligibility"()
        RETURNS trigger LANGUAGE plpgsql AS $$
        DECLARE
            document_booking uuid;
            document_type text;
            booking_status text;
        BEGIN
            SELECT "BookingId", "Type" INTO document_booking, document_type FROM public."TravelDocuments" WHERE "Id" = NEW."DocumentId";
            IF document_booking IS NULL THEN
                RETURN NEW;
            END IF;

            SELECT "Status" INTO booking_status FROM public."Booking" WHERE "Id" = document_booking FOR SHARE;
            IF NOT FOUND OR
                (document_type = 'PaymentInstructions' AND booking_status NOT IN ('Pending', 'Confirmed', 'Completed')) OR
                (document_type <> 'PaymentInstructions' AND booking_status NOT IN ('Confirmed', 'Completed')) THEN
                RAISE EXCEPTION USING ERRCODE = '23514', CONSTRAINT = 'CK_TravelDocuments_BookingEligibility', MESSAGE = 'The document booking is ineligible.';
            END IF;
            RETURN NEW;
        END;
        $$;

        CREATE TRIGGER "TR_TravelDocumentRevisions_EnforceBookingEligibility"
        BEFORE INSERT ON public."TravelDocumentRevisions"
        FOR EACH ROW EXECUTE FUNCTION public."EnforceTravelDocumentBookingEligibility"();
        """;

    private const string DocumentAuditImmutability = """
        CREATE FUNCTION public."PreventDocumentAuditRecordMutation"()
        RETURNS trigger
        LANGUAGE plpgsql
        AS $$
        BEGIN
            IF TG_OP = 'TRUNCATE' THEN
                RAISE EXCEPTION 'Document audit records cannot be truncated.';
            END IF;

            IF TG_OP = 'UPDATE' THEN
                RAISE EXCEPTION 'Document audit records are immutable.';
            END IF;

            IF OLD."RetentionExpiresAt" > CURRENT_TIMESTAMP THEN
                RAISE EXCEPTION 'Document audit records cannot be deleted before their retention period expires.';
            END IF;

            RETURN OLD;
        END;
        $$;

        CREATE TRIGGER "TR_DocumentAuditRecords_RejectMutation"
        BEFORE UPDATE OR DELETE ON "DocumentAuditRecords"
        FOR EACH ROW EXECUTE FUNCTION public."PreventDocumentAuditRecordMutation"();

        CREATE TRIGGER "TR_DocumentAuditRecords_RejectTruncate"
        BEFORE TRUNCATE ON "DocumentAuditRecords"
        FOR EACH STATEMENT EXECUTE FUNCTION public."PreventDocumentAuditRecordMutation"();
        """;

    private const string PaymentHistoryImmutability = """
        CREATE FUNCTION public."RejectPaymentHistoryMutation"()
        RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION USING ERRCODE = '23514', MESSAGE = 'Payment records and audit evidence are append-only.';
        END;
        $$;
        CREATE TRIGGER "TR_PaymentAudits_Immutable" BEFORE UPDATE OR DELETE ON "PaymentAudits"
            FOR EACH ROW EXECUTE FUNCTION public."RejectPaymentHistoryMutation"();
        CREATE TRIGGER "TR_PaymentInstructions_Immutable" BEFORE UPDATE ON "PaymentInstructionSnapshots"
            FOR EACH ROW EXECUTE FUNCTION public."RejectPaymentHistoryMutation"();

        CREATE FUNCTION public."EnforcePaymentVersionAdvance"()
        RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            IF NEW IS DISTINCT FROM OLD AND NEW."Version" <= OLD."Version" THEN
                RAISE EXCEPTION USING ERRCODE = '23514', MESSAGE = 'Payment record versions must advance.';
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER "TR_PaymentAccounts_Version" BEFORE UPDATE ON "PaymentAccounts"
            FOR EACH ROW EXECUTE FUNCTION public."EnforcePaymentVersionAdvance"();
        CREATE TRIGGER "TR_BookingPaymentHistories_Version" BEFORE UPDATE ON "BookingPaymentHistories"
            FOR EACH ROW EXECUTE FUNCTION public."EnforcePaymentVersionAdvance"();
        """;

    private const string DispositionHistoryImmutability = """
        CREATE FUNCTION disposition_history.reject_history_mutation()
        RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION USING ERRCODE = '23514', MESSAGE = 'Document disposition history is append-only.';
        END;
        $$;

        CREATE TRIGGER "TR_entries_AppendOnly" BEFORE UPDATE OR DELETE ON disposition_history.entries
            FOR EACH ROW EXECUTE FUNCTION disposition_history.reject_history_mutation();
        CREATE TRIGGER "TR_entries_RejectTruncate" BEFORE TRUNCATE ON disposition_history.entries
            FOR EACH STATEMENT EXECUTE FUNCTION disposition_history.reject_history_mutation();
        CREATE TRIGGER "TR_watermarks_AppendOnly" BEFORE UPDATE OR DELETE ON disposition_history.watermarks
            FOR EACH ROW EXECUTE FUNCTION disposition_history.reject_history_mutation();
        CREATE TRIGGER "TR_watermarks_RejectTruncate" BEFORE TRUNCATE ON disposition_history.watermarks
            FOR EACH STATEMENT EXECUTE FUNCTION disposition_history.reject_history_mutation();
        """;

    // A rollback must never erase financial history or the disposition history that restore suppression depends on.
    private const string RefuseToEraseHistory = """
        DO $$ BEGIN
            IF EXISTS (SELECT 1 FROM "PaymentAccounts") OR EXISTS (SELECT 1 FROM "BookingPaymentHistories")
                OR EXISTS (SELECT 1 FROM "PaymentAudits") OR EXISTS (SELECT 1 FROM "PaymentInstructionSnapshots") THEN
                RAISE EXCEPTION 'Payment history exists. Use an approved forward recovery or restore procedure.';
            END IF;
            IF EXISTS (SELECT 1 FROM disposition_history.entries) OR EXISTS (SELECT 1 FROM disposition_history.watermarks) THEN
                RAISE EXCEPTION 'Document disposition history exists. Use an approved forward recovery or restore procedure.';
            END IF;
        END $$;
        """;

    private const string DropObjects = """
        DROP TABLE "document_maintenance".scheduler_executions;
        DROP TABLE "document_maintenance".scheduler_jobs;
        DROP TRIGGER "TR_watermarks_RejectTruncate" ON disposition_history.watermarks;
        DROP TRIGGER "TR_watermarks_AppendOnly" ON disposition_history.watermarks;
        DROP TRIGGER "TR_entries_RejectTruncate" ON disposition_history.entries;
        DROP TRIGGER "TR_entries_AppendOnly" ON disposition_history.entries;
        DROP FUNCTION disposition_history.reject_history_mutation();
        DROP TRIGGER "TR_BookingPaymentHistories_Version" ON "BookingPaymentHistories";
        DROP TRIGGER "TR_PaymentAccounts_Version" ON "PaymentAccounts";
        DROP TRIGGER "TR_PaymentInstructions_Immutable" ON "PaymentInstructionSnapshots";
        DROP TRIGGER "TR_PaymentAudits_Immutable" ON "PaymentAudits";
        DROP FUNCTION public."EnforcePaymentVersionAdvance"();
        DROP FUNCTION public."RejectPaymentHistoryMutation"();
        DROP TRIGGER "TR_DocumentAuditRecords_RejectTruncate" ON "DocumentAuditRecords";
        DROP TRIGGER "TR_DocumentAuditRecords_RejectMutation" ON "DocumentAuditRecords";
        DROP FUNCTION public."PreventDocumentAuditRecordMutation"();
        DROP TRIGGER "TR_TravelDocumentRevisions_EnforceBookingEligibility" ON public."TravelDocumentRevisions";
        DROP FUNCTION public."EnforceTravelDocumentBookingEligibility"();
        """;

    /// <summary>Creates the Admin objects outside the EF Core model after the model tables exist.</summary>
    /// <param name="migrationBuilder">The builder of the migration that creates the Admin schema.</param>
    internal static void Apply(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(RequireSupportedCharacterClassification);
        migrationBuilder.Sql(SingleActiveFinalizedRevision);
        migrationBuilder.Sql(BookingEligibility);
        migrationBuilder.Sql(DocumentAuditImmutability);
        migrationBuilder.Sql(PaymentHistoryImmutability);
        migrationBuilder.Sql(DispositionHistoryImmutability);
        migrationBuilder.Sql(DocumentMaintenanceScheduler);
    }

    /// <summary>
    /// Refuses to continue while payment or disposition history exists, then drops the Admin functions, triggers and
    /// scheduler tables before EF drops the model tables.
    /// </summary>
    /// <param name="migrationBuilder">The builder of the migration that removes the Admin schema.</param>
    internal static void Revert(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(RefuseToEraseHistory);
        migrationBuilder.Sql(DropObjects);
    }
}
