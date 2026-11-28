ALTER TABLE public."PaymentAudits" ADD "ActiveStaffCount" integer;

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261128175136_RecordPaymentApprovalStaffCount', '11.0.0');
