CREATE EXTENSION IF NOT EXISTS citext CASCADE;
CREATE EXTENSION IF NOT EXISTS unaccent CASCADE;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261123115144_AddCustomerOptionSearchUnaccent', '11.0.0');

CREATE INDEX "IX_PaymentAudits_TargetId_Sequence" ON "PaymentAudits" ("TargetId", "Sequence");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261123164511_IndexPaymentAuditsByTargetAndSequence', '11.0.0');
