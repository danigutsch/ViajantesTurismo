SELECT pg_catalog.to_regclass('branding."BrandingSettings"') IS NOT NULL
   AND pg_catalog.to_regclass('branding."BrandingSettingsRevisions"') IS NOT NULL
   AND pg_catalog.to_regclass('branding.outbox_messages') IS NOT NULL;
