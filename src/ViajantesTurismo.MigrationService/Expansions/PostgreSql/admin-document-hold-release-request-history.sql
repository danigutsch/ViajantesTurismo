ALTER TABLE disposition_history.entries ADD "ActiveStaffCount" integer;

ALTER TABLE disposition_history.entries ADD "ReleaseRequestId" uuid;

ALTER TABLE disposition_history.entries ADD CONSTRAINT "CK_entries_HoldReleaseRequestNamed" CHECK ("Kind" NOT IN ('HoldReleaseProposed', 'HoldReleaseWithdrawn') OR ("DocumentLineageId" IS NOT NULL AND "ActorId" IS NOT NULL AND "ReleaseRequestId" IS NOT NULL AND ("Kind" <> 'HoldReleaseProposed' OR ("ReasonCode" IS NOT NULL AND "ActiveStaffCount" IS NOT NULL))));

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261130014204_AddDocumentHoldReleaseRequestHistory', '11.0.0');
