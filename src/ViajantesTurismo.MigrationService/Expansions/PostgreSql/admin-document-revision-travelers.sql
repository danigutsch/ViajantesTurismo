ALTER TABLE public."DocumentDrafts" ADD "TravelerCustomerIds" uuid[] NOT NULL DEFAULT ARRAY[]::uuid[];

UPDATE public."DocumentDrafts" AS revision
SET "TravelerCustomerIds" = CASE
        WHEN booking."CompanionCustomer_CustomerId" IS NULL
            THEN ARRAY[booking."PrincipalCustomer_CustomerId"]
        ELSE ARRAY[booking."PrincipalCustomer_CustomerId", booking."CompanionCustomer_CustomerId"]
    END
FROM public."Booking" AS booking
WHERE revision."BookingId" = booking."Id"
  AND pg_catalog.cardinality(revision."TravelerCustomerIds") = 0;

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261129231901_RecordDocumentRevisionTravelers', '11.0.0');
