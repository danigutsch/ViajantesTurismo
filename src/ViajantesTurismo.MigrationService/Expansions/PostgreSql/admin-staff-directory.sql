CREATE SCHEMA IF NOT EXISTS staff;

CREATE TABLE staff.directory_audit (
    "Id" uuid NOT NULL,
    "MemberId" uuid NOT NULL,
    "Change" character varying(32) NOT NULL,
    "ActorId" character varying(128) NOT NULL,
    "ActiveStaffCount" integer NOT NULL,
    "OccurredAtUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_directory_audit" PRIMARY KEY ("Id")
);

CREATE TABLE staff.members (
    "Id" uuid NOT NULL,
    "SubjectId" character varying(128) NOT NULL,
    "DisplayName" character varying(128) NOT NULL,
    "IsActive" boolean NOT NULL,
    "RegisteredAt" timestamp with time zone NOT NULL,
    "DeactivatedAt" timestamp with time zone,
    CONSTRAINT "PK_members" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_directory_audit_MemberId_OccurredAtUtc" ON staff.directory_audit ("MemberId", "OccurredAtUtc");

CREATE INDEX "IX_members_IsActive" ON staff.members ("IsActive");

CREATE UNIQUE INDEX "IX_members_SubjectId" ON staff.members ("SubjectId");

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261128173242_AddStaffDirectory', '11.0.0');
