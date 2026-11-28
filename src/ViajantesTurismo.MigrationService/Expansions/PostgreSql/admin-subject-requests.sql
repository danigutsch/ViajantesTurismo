CREATE SCHEMA IF NOT EXISTS privacy;

CREATE TABLE privacy.subject_request_audit (
    "Id" uuid NOT NULL,
    "CaseId" uuid NOT NULL,
    "Action" character varying(32) NOT NULL,
    "Status" character varying(32) NOT NULL,
    "ActorId" character varying(128) NOT NULL,
    "ActiveStaffCount" integer,
    "VerificationMethod" character varying(32),
    "RefusalReason" character varying(32),
    "ErasedRecordCount" integer,
    "RetainedRecordCount" integer,
    "OccurredAtUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_subject_request_audit" PRIMARY KEY ("Id")
);

CREATE TABLE privacy.subject_requests (
    "Id" uuid NOT NULL,
    "Kind" character varying(32) NOT NULL,
    "SubjectCustomerId" uuid NOT NULL,
    "CaseReference" character varying(128) NOT NULL,
    "ReceivedAt" timestamp with time zone NOT NULL,
    "OpenedBy" character varying(128) NOT NULL,
    "OpenedAt" timestamp with time zone NOT NULL,
    "Status" character varying(32) NOT NULL,
    "VerificationMethod" character varying(32),
    "VerificationReference" character varying(128),
    "VerifiedBy" character varying(128),
    "VerifiedAt" timestamp with time zone,
    "ExportDeliveryCount" integer NOT NULL,
    "LastExportedAt" timestamp with time zone,
    "ErasureRequestedBy" character varying(128),
    "ErasureRequestedAt" timestamp with time zone,
    "ErasureRequestActiveStaffCount" integer,
    "ErasureApprovedBy" character varying(128),
    "ErasureApprovedAt" timestamp with time zone,
    "ErasureApprovalActiveStaffCount" integer,
    "RefusalReason" character varying(32),
    "ErasedDraftRevisionCount" integer,
    "RetainedFinalizedRevisionCount" integer,
    "RejectionReasonCode" character varying(128),
    "ClosedBy" character varying(128),
    "ClosedAt" timestamp with time zone,
    CONSTRAINT "PK_subject_requests" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_subject_request_audit_CaseId_OccurredAtUtc" ON privacy.subject_request_audit ("CaseId", "OccurredAtUtc");

CREATE INDEX "IX_subject_requests_OpenedAt" ON privacy.subject_requests ("OpenedAt");

CREATE INDEX "IX_subject_requests_SubjectCustomerId" ON privacy.subject_requests ("SubjectCustomerId");

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261128220941_AddSubjectRequestCases', '11.0.0');
