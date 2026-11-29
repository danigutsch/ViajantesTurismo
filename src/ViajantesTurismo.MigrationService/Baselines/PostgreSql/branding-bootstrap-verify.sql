SELECT EXISTS (
    SELECT 1
    FROM branding."BrandingSettings" AS current_settings
    JOIN branding."BrandingSettingsRevisions" AS revision
      ON revision."SourceEpoch" = current_settings."SourceEpoch"
     AND revision."SourceRevision" = current_settings."SourceRevision"
    WHERE current_settings."SourceRevision" > 0
);
