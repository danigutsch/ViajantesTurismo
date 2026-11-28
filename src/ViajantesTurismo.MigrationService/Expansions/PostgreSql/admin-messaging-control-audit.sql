CREATE SCHEMA IF NOT EXISTS operations;

CREATE TABLE operations.messaging_control_audit (
    "RequestId" uuid NOT NULL,
    "Action" character varying(64) NOT NULL,
    "EventId" character varying(256) NOT NULL,
    "ActorId" character varying(128) NOT NULL,
    "Reason" character varying(500) NOT NULL,
    "OccurredAtUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_messaging_control_audit" PRIMARY KEY ("RequestId")
);

CREATE INDEX "IX_messaging_control_audit_EventId_OccurredAtUtc" ON operations.messaging_control_audit ("EventId", "OccurredAtUtc");

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261128233009_AddMessagingControlAudit', '11.0.0');
