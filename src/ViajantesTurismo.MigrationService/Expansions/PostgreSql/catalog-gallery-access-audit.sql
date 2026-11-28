CREATE SCHEMA IF NOT EXISTS operations;

CREATE TABLE operations.gallery_access_audit (
    "Id" uuid NOT NULL,
    "Access" character varying(64) NOT NULL,
    "ActorId" character varying(128) NOT NULL,
    "CatalogTourId" uuid,
    "Sequence" bigint,
    "WorkflowCorrelationId" uuid,
    "Found" boolean NOT NULL,
    "OccurredAtUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_gallery_access_audit" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_gallery_access_audit_WorkflowCorrelationId_OccurredAtUtc" ON operations.gallery_access_audit ("WorkflowCorrelationId", "OccurredAtUtc");

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261128213315_AddGalleryOperationsAccessAudit', '11.0.0');
