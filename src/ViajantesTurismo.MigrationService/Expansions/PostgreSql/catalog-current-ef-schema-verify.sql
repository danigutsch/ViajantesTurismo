WITH tables AS (
    SELECT pg_catalog.to_regclass('public."CatalogTourReadModels"') AS tour,
           pg_catalog.to_regclass('public."CatalogGalleryPlacementIntents"') AS intent
), expected_columns(relation_id, column_name, column_type, is_required, default_expressions) AS (
    VALUES
        ((SELECT tour FROM tables), 'GalleryCoverId', 'uuid'::regtype, false, NULL),
        ((SELECT tour FROM tables), 'GalleryPhotoIds', 'uuid[]'::regtype, false, NULL),
        ((SELECT tour FROM tables), 'GalleryPosition', 'bigint'::regtype, true, ARRAY['0', '0::bigint', '''0''::bigint']),
        ((SELECT intent FROM tables), 'Id', 'uuid'::regtype, true, NULL),
        ((SELECT intent FROM tables), 'CatalogTourId', 'uuid'::regtype, true, NULL),
        ((SELECT intent FROM tables), 'Sequence', 'bigint'::regtype, true, NULL),
        ((SELECT intent FROM tables), 'PhotoIds', 'uuid[]'::regtype, true, NULL),
        ((SELECT intent FROM tables), 'CoverId', 'uuid'::regtype, false, NULL),
        ((SELECT intent FROM tables), 'CanPublish', 'boolean'::regtype, true, NULL),
        ((SELECT intent FROM tables), 'AppendsUploadedPhoto', 'boolean'::regtype, true, ARRAY['false']),
        ((SELECT intent FROM tables), 'BootstrapWakeId', 'uuid'::regtype, false, NULL)
)
SELECT pg_catalog.to_regprocedure('public.unaccent(text)') IS NOT NULL
   AND EXISTS (
       SELECT 1
       FROM pg_catalog.pg_extension AS extension
       JOIN pg_catalog.pg_namespace AS schema ON schema.oid = extension.extnamespace
       WHERE extension.extname = 'unaccent' AND schema.nspname = 'public')
   AND NOT EXISTS (
       SELECT 1 FROM expected_columns AS expected
       WHERE NOT EXISTS (
           SELECT 1
           FROM pg_catalog.pg_attribute AS attribute
           JOIN pg_catalog.pg_class AS relation ON relation.oid = attribute.attrelid
           LEFT JOIN pg_catalog.pg_attrdef AS default_value
               ON default_value.adrelid = relation.oid AND default_value.adnum = attribute.attnum
           WHERE attribute.attrelid = expected.relation_id
             AND relation.relkind IN ('r', 'p')
             AND attribute.attname = expected.column_name
             AND attribute.atttypid = expected.column_type
             AND attribute.attnotnull = expected.is_required
             AND attribute.attnum > 0 AND NOT attribute.attisdropped
             AND CASE WHEN expected.default_expressions IS NULL THEN NOT attribute.atthasdef
                 ELSE pg_catalog.pg_get_expr(default_value.adbin, default_value.adrelid)
                     = ANY(expected.default_expressions)
             END))
   AND EXISTS (
       SELECT 1
       FROM pg_catalog.pg_constraint AS definition
       JOIN pg_catalog.pg_attribute AS key_column
           ON key_column.attrelid = definition.conrelid AND key_column.attnum = definition.conkey[1]
       WHERE definition.conrelid = (SELECT intent FROM tables)
         AND definition.conname = 'PK_CatalogGalleryPlacementIntents'
         AND definition.contype = 'p' AND definition.convalidated
         AND pg_catalog.cardinality(definition.conkey) = 1 AND key_column.attname = 'Id')
   AND EXISTS (
       SELECT 1
       FROM pg_catalog.pg_index AS definition
       JOIN pg_catalog.pg_class AS index_relation ON index_relation.oid = definition.indexrelid
       JOIN pg_catalog.pg_am AS method ON method.oid = index_relation.relam
       WHERE index_relation.relname = 'IX_CatalogGalleryPlacementIntents_CatalogTourId_Sequence'
         AND definition.indrelid = (SELECT intent FROM tables)
         AND method.amname = 'btree'
         AND definition.indislive AND definition.indisready AND definition.indisvalid
         AND definition.indisunique
         AND definition.indnatts = 2 AND definition.indnkeyatts = 2
         AND pg_catalog.pg_get_indexdef(definition.indexrelid, 1, true) = '"CatalogTourId"'
         AND pg_catalog.pg_get_indexdef(definition.indexrelid, 2, true) = '"Sequence"'
         AND pg_catalog.pg_index_column_has_property(definition.indexrelid, 1, 'desc') IS FALSE
         AND pg_catalog.pg_index_column_has_property(definition.indexrelid, 2, 'desc') IS FALSE
         AND pg_catalog.pg_index_column_has_property(definition.indexrelid, 1, 'nulls_first') IS FALSE
         AND pg_catalog.pg_index_column_has_property(definition.indexrelid, 2, 'nulls_first') IS FALSE
         AND definition.indexprs IS NULL AND definition.indpred IS NULL)
   AND (
       SELECT count(*) = 5
       FROM public."__EFMigrationsHistory"
       WHERE "MigrationId" IN (
           '20261123103241_ProjectCatalogGalleryPlacement',
           '20261123105846_JournalCatalogGalleryPlacement',
           '20261123112125_RecordCatalogGalleryUploadAppends',
           '20261123114037_RetainCatalogGalleryBootstrapWake',
           '20261123152104_AddCatalogGalleryOptionSearchUnaccent'));
