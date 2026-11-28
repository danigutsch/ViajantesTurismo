ALTER TABLE privacy.subject_requests ADD "CustomerAnonymized" boolean;

ALTER TABLE privacy.subject_requests ADD "ErasedBookingNoteCount" integer;

ALTER TABLE privacy.subject_requests ADD "RestrictedFinancialRecordCount" integer;

ALTER TABLE public."Customers" ADD "AnonymizedAt" timestamp with time zone;

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261128221619_AddSubjectRequestCustomerScope', '11.0.0');
