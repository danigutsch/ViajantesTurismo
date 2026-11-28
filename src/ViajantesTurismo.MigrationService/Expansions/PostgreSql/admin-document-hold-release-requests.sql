CREATE TABLE disposition_hold.release_requests (
    "Id" uuid NOT NULL,
    "HoldId" uuid NOT NULL,
    "DocumentLineageId" uuid NOT NULL,
    "ProposedBy" character varying(128) NOT NULL,
    "ReasonCode" character varying(128) NOT NULL,
    "ProposedAt" timestamp with time zone NOT NULL,
    "RequestActiveStaffCount" integer NOT NULL,
    "ApprovedBy" character varying(128),
    "ApprovedAt" timestamp with time zone,
    "ApprovalActiveStaffCount" integer,
    CONSTRAINT "PK_release_requests" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_release_requests_DocumentLineageId" ON disposition_hold.release_requests ("DocumentLineageId");

CREATE UNIQUE INDEX "IX_release_requests_HoldId_Pending" ON disposition_hold.release_requests ("HoldId") WHERE "ApprovedAt" IS NULL;

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261128182002_AddDocumentHoldReleaseRequests', '11.0.0');
