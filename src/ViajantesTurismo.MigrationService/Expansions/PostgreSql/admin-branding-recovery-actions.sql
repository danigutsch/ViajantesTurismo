CREATE TABLE branding_projection.recovery_actions (
    "RequestId" uuid NOT NULL,
    "Kind" character varying(32) NOT NULL,
    "ActorId" character varying(128) NOT NULL,
    "Reason" character varying(256) NOT NULL,
    "IncidentReference" character varying(256),
    "ExpectedEpoch" uuid,
    "ExpectedRevision" bigint,
    "EventId" uuid,
    "TargetEpoch" uuid,
    "TargetRevision" bigint,
    "OccurredAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_recovery_actions" PRIMARY KEY ("RequestId")
);

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261128192043_AddBrandingRecoveryActions', '11.0.0');
