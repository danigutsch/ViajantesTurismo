ALTER TABLE "CatalogTourReadModels" ADD "GalleryCoverId" uuid;

ALTER TABLE "CatalogTourReadModels" ADD "GalleryPhotoIds" uuid[];

ALTER TABLE "CatalogTourReadModels" ADD "GalleryPosition" bigint NOT NULL DEFAULT 0;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261123103241_ProjectCatalogGalleryPlacement', '11.0.0');

CREATE TABLE "CatalogGalleryPlacementIntents" (
    "Id" uuid NOT NULL,
    "CatalogTourId" uuid NOT NULL,
    "Sequence" bigint NOT NULL,
    "PhotoIds" uuid[] NOT NULL,
    "CoverId" uuid,
    "CanPublish" boolean NOT NULL,
    CONSTRAINT "PK_CatalogGalleryPlacementIntents" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_CatalogGalleryPlacementIntents_CatalogTourId_Sequence" ON "CatalogGalleryPlacementIntents" ("CatalogTourId", "Sequence");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261123105846_JournalCatalogGalleryPlacement', '11.0.0');

ALTER TABLE "CatalogGalleryPlacementIntents" ADD "AppendsUploadedPhoto" boolean NOT NULL DEFAULT FALSE;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261123112125_RecordCatalogGalleryUploadAppends', '11.0.0');

ALTER TABLE "CatalogGalleryPlacementIntents" ADD "BootstrapWakeId" uuid;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261123114037_RetainCatalogGalleryBootstrapWake', '11.0.0');

CREATE EXTENSION IF NOT EXISTS unaccent CASCADE;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261123152104_AddCatalogGalleryOptionSearchUnaccent', '11.0.0');
