CREATE SCHEMA IF NOT EXISTS disposition_history;

CREATE TABLE disposition_history.entries (
    "Id" uuid NOT NULL,
    "Kind" character varying(32) NOT NULL,
    "TargetId" uuid NOT NULL,
    "DocumentLineageId" uuid,
    "OccurredAt" timestamp with time zone NOT NULL,
    "HoldBasis" character varying(48),
    "PurposeCode" character varying(128),
    "AuthorityReference" character varying(128),
    "ActorId" character varying(128),
    "ReasonCode" character varying(128),
    "EffectiveFrom" timestamp with time zone,
    "ReviewDueAt" timestamp with time zone,
    "ExpiresAt" timestamp with time zone,
    CONSTRAINT "PK_entries" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_entries_HoldChangeAttributed" CHECK ("Kind" NOT IN ('HoldPlaced', 'HoldReleased') OR ("DocumentLineageId" IS NOT NULL AND "ActorId" IS NOT NULL
    AND ("Kind" <> 'HoldReleased' OR "ReasonCode" IS NOT NULL))),
    CONSTRAINT "CK_entries_HoldPlacementComplete" CHECK ("Kind" <> 'HoldPlaced' OR ("HoldBasis" IS NOT NULL AND "PurposeCode" IS NOT NULL AND "AuthorityReference" IS NOT NULL
    AND "EffectiveFrom" IS NOT NULL AND "ReviewDueAt" IS NOT NULL))
);

CREATE TABLE disposition_history.watermarks (
    "Id" uuid NOT NULL,
    "CompleteThrough" timestamp with time zone NOT NULL,
    "RecordedBy" character varying(128) NOT NULL,
    "RecordedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_watermarks" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_entries_OccurredAt" ON disposition_history.entries ("OccurredAt");

CREATE INDEX "IX_watermarks_CompleteThrough" ON disposition_history.watermarks ("CompleteThrough");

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

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261129030158_AddDocumentDispositionHistory', '11.0.0');
