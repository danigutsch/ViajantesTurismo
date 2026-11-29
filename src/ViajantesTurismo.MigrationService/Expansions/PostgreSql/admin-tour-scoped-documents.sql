ALTER TABLE public."DocumentLineages" ALTER COLUMN "BookingId" DROP NOT NULL;

ALTER TABLE public."DocumentLineages" ADD "TourId" uuid;

ALTER TABLE public."DocumentDrafts" ALTER COLUMN "BookingId" DROP NOT NULL;

ALTER TABLE public."DocumentDrafts" ADD "TourId" uuid;

ALTER TABLE public."DocumentAuditRecords" ADD "TourId" uuid;

CREATE UNIQUE INDEX "UX_DocumentLineages_TourId_Type" ON public."DocumentLineages" ("TourId", "Type");

ALTER TABLE public."DocumentLineages" ADD CONSTRAINT "CK_DocumentLineages_BookingOrTour" CHECK (("BookingId" IS NULL) <> ("TourId" IS NULL));

CREATE UNIQUE INDEX "UX_DocumentDrafts_TourId_Type_Revision" ON public."DocumentDrafts" ("TourId", "Type", "Revision");

ALTER TABLE public."DocumentDrafts" ADD CONSTRAINT "CK_DocumentDrafts_BookingOrTour" CHECK (("BookingId" IS NULL) <> ("TourId" IS NULL));

CREATE OR REPLACE FUNCTION public."EnforceDocumentDraftBookingEligibility"()
RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE booking_status text;
BEGIN
    IF NEW."BookingId" IS NULL THEN
        RETURN NEW;
    END IF;

    SELECT "Status" INTO booking_status FROM public."Booking" WHERE "Id" = NEW."BookingId" FOR SHARE;
    IF NOT FOUND OR
        (NEW."Type" = 'PaymentInstructions' AND booking_status NOT IN ('Pending', 'Confirmed', 'Completed')) OR
        (NEW."Type" <> 'PaymentInstructions' AND booking_status NOT IN ('Confirmed', 'Completed')) THEN
        RAISE EXCEPTION USING ERRCODE = '23514', CONSTRAINT = 'CK_DocumentDrafts_BookingEligibility', MESSAGE = 'The document booking is ineligible.';
    END IF;
    RETURN NEW;
END;
$$;

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261128213641_AddTourScopedDocuments', '11.0.0');
