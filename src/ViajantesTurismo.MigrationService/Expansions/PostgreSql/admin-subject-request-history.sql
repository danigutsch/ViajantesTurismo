ALTER TABLE disposition_history.entries ADD "SubjectCustomerId" uuid;

ALTER TABLE disposition_history.entries ADD "SubjectRequestKind" character varying(32);

ALTER TABLE disposition_history.entries ADD "VerificationMethod" character varying(32);

ALTER TABLE disposition_history.entries ADD CONSTRAINT "CK_entries_SubjectRequestNamed" CHECK ("Kind" NOT IN ('SubjectRequestOpened', 'SubjectIdentityVerified', 'SubjectAccessExportDelivered', 'SubjectErasureRequested', 'SubjectErasureCompleted', 'SubjectErasureRefused', 'SubjectRequestRejected') OR ("SubjectCustomerId" IS NOT NULL AND "SubjectRequestKind" IS NOT NULL AND "ActorId" IS NOT NULL));

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261130023218_AddSubjectRequestHistory', '11.0.0');
