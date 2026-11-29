CREATE TABLE public."PhotoCreditAuditRecords" (
    "Id" uuid NOT NULL,
    "ImageId" uuid NOT NULL,
    "Operation" character varying(32) NOT NULL,
    "ActorId" character varying(256) NOT NULL,
    "OccurredAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_PhotoCreditAuditRecords" PRIMARY KEY ("Id")
);

CREATE TABLE public."PhotoCredits" (
    "ImageId" uuid NOT NULL,
    "CreatorName" character varying(256) NOT NULL,
    "CreatorKind" character varying(32) NOT NULL,
    "WorkTitle" character varying(256),
    "SourceUrl" character varying(2048),
    "License" character varying(32) NOT NULL,
    "LicenseTermsUrl" character varying(2048),
    "Status" character varying(32) NOT NULL,
    CONSTRAINT "PK_PhotoCredits" PRIMARY KEY ("ImageId")
);

CREATE INDEX "IX_PhotoCreditAuditRecords_ImageId_OccurredAt_Id" ON public."PhotoCreditAuditRecords" ("ImageId", "OccurredAt", "Id");

CREATE INDEX "IX_PhotoCredits_Status" ON public."PhotoCredits" ("Status");

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261129003212_AddCatalogPhotoCredits', '11.0.0');
