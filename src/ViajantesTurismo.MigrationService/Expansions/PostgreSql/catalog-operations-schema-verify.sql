WITH relations AS (
    SELECT relation.oid, schema.nspname, relation.relname
    FROM pg_catalog.pg_class AS relation
    JOIN pg_catalog.pg_namespace AS schema ON schema.oid = relation.relnamespace
    WHERE relation.relkind = 'r'
        AND (schema.nspname = 'public' AND relation.relname = 'CatalogGalleryPlacementIntents'
            OR schema.nspname = 'messaging' AND relation.relname IN ('integration_event_inbox_duplicates', 'idempotency_keys'))
), expected_columns(schema_name, table_name, column_name, column_type, required) AS (
    VALUES
        ('public', 'CatalogGalleryPlacementIntents', 'AcceptedAtUtc', 'timestamp with time zone', false),
        ('messaging', 'integration_event_inbox_duplicates', 'Scope', 'character varying(200)', true),
        ('messaging', 'integration_event_inbox_duplicates', 'Key', 'character varying(255)', true),
        ('messaging', 'integration_event_inbox_duplicates', 'ConsumerName', 'character varying(200)', true),
        ('messaging', 'integration_event_inbox_duplicates', 'EventId', 'uuid', true),
        ('messaging', 'integration_event_inbox_duplicates', 'DuplicateCount', 'integer', true),
        ('messaging', 'integration_event_inbox_duplicates', 'LastObservedAt', 'timestamp with time zone', true)
), expected_indexes(index_name, unique_keys, column_names, descending) AS (
    VALUES
        ('IX_integration_event_inbox_duplicates_ConsumerName_EventId', true,
            ARRAY['ConsumerName', 'EventId'], ARRAY[false, false]),
        ('IX_integration_event_inbox_duplicates_ConsumerName_LastObserve~', false,
            ARRAY['ConsumerName', 'LastObservedAt', 'EventId'], ARRAY[false, true, true])
), duplicate_table AS (
    SELECT oid FROM relations
    WHERE nspname = 'messaging' AND relname = 'integration_event_inbox_duplicates'
), constraints AS (
    SELECT definition.conname, definition.contype, definition.confrelid, definition.confkey,
        definition.confdeltype, ARRAY(
        SELECT column_definition.attname::text
        FROM pg_catalog.unnest(definition.conkey) WITH ORDINALITY AS key_column(attribute_number, ordinal)
        JOIN pg_catalog.pg_attribute AS column_definition
            ON column_definition.attrelid = definition.conrelid AND column_definition.attnum = key_column.attribute_number
        ORDER BY key_column.ordinal
    ) AS column_names
    FROM pg_catalog.pg_constraint AS definition
    JOIN duplicate_table AS target ON target.oid = definition.conrelid
    WHERE definition.convalidated
)
SELECT NOT EXISTS (
       SELECT 1 FROM expected_columns AS expected
       WHERE NOT EXISTS (
           SELECT 1 FROM relations AS relation
           JOIN pg_catalog.pg_attribute AS column_definition ON column_definition.attrelid = relation.oid
           WHERE relation.nspname = expected.schema_name AND relation.relname = expected.table_name
               AND column_definition.attname = expected.column_name
               AND column_definition.attnum > 0 AND NOT column_definition.attisdropped
               AND column_definition.attnotnull = expected.required AND NOT column_definition.atthasdef
               AND pg_catalog.format_type(column_definition.atttypid, column_definition.atttypmod) = expected.column_type
       )
   )
   AND EXISTS (
       SELECT 1 FROM constraints
       WHERE conname = 'PK_integration_event_inbox_duplicates' AND contype = 'p'
           AND column_names = ARRAY['Scope', 'Key']
   )
   AND EXISTS (
       SELECT 1 FROM constraints AS definition
       JOIN relations AS referenced ON referenced.oid = definition.confrelid
       WHERE referenced.nspname = 'messaging' AND referenced.relname = 'idempotency_keys'
           AND definition.conname = 'FK_integration_event_inbox_duplicates_idempotency_keys_Scope_K~'
           AND definition.contype = 'f' AND definition.confdeltype = 'c'
           AND definition.column_names = ARRAY['Scope', 'Key']
           AND ARRAY(
               SELECT column_definition.attname::text
               FROM pg_catalog.unnest(definition.confkey) WITH ORDINALITY AS key_column(attribute_number, ordinal)
               JOIN pg_catalog.pg_attribute AS column_definition
                   ON column_definition.attrelid = referenced.oid AND column_definition.attnum = key_column.attribute_number
               ORDER BY key_column.ordinal
           ) = ARRAY['Scope', 'Key']
   )
   AND (
       SELECT count(*) = 2 FROM expected_indexes AS expected
       CROSS JOIN duplicate_table AS target
       JOIN pg_catalog.pg_index AS definition ON definition.indrelid = target.oid
       JOIN pg_catalog.pg_class AS index_relation
           ON index_relation.oid = definition.indexrelid AND index_relation.relname = expected.index_name
       JOIN pg_catalog.pg_am AS access_method ON access_method.oid = index_relation.relam
       WHERE access_method.amname = 'btree'
           AND definition.indisvalid AND definition.indisready AND definition.indislive
           AND definition.indisunique = expected.unique_keys AND definition.indpred IS NULL AND definition.indexprs IS NULL
           AND definition.indnatts = pg_catalog.cardinality(expected.column_names)
           AND definition.indnkeyatts = definition.indnatts
           AND NOT EXISTS (
               SELECT 1
               FROM pg_catalog.unnest(definition.indkey) WITH ORDINALITY AS key_column(attribute_number, ordinal)
               LEFT JOIN pg_catalog.pg_attribute AS indexed_column
                   ON indexed_column.attrelid = target.oid AND indexed_column.attnum = key_column.attribute_number
               WHERE indexed_column.attname::text IS DISTINCT FROM expected.column_names[key_column.ordinal::integer]
                   OR pg_catalog.pg_index_column_has_property(index_relation.oid, key_column.ordinal::integer, 'desc')
                       IS DISTINCT FROM expected.descending[key_column.ordinal::integer]
                   OR pg_catalog.pg_index_column_has_property(index_relation.oid, key_column.ordinal::integer, 'nulls_first')
                       IS DISTINCT FROM expected.descending[key_column.ordinal::integer]
           )
   )
   AND NOT EXISTS (
       -- Inference can select every matching unique index, including one with reversed or included columns.
       SELECT 1 FROM duplicate_table AS target
       JOIN pg_catalog.pg_index AS definition ON definition.indrelid = target.oid
       WHERE definition.indisunique AND NOT definition.indimmediate
           AND definition.indisvalid AND definition.indisready AND definition.indislive
           AND definition.indnkeyatts = 2
           AND ARRAY(
               SELECT indexed_column.attname::text
               FROM pg_catalog.unnest(definition.indkey) WITH ORDINALITY AS key_column(attribute_number, ordinal)
               JOIN pg_catalog.pg_attribute AS indexed_column
                   ON indexed_column.attrelid = target.oid AND indexed_column.attnum = key_column.attribute_number
               WHERE key_column.ordinal <= definition.indnkeyatts
           ) @> ARRAY['ConsumerName', 'EventId']
   )
   AND (
       SELECT count(*) = 3 FROM public."__EFMigrationsHistory"
       WHERE "MigrationId" IN (
           '20261123152104_AddCatalogGalleryOptionSearchUnaccent',
           '20261124085349_RecordCatalogGalleryAcceptanceTime',
           '20261124091141_ObserveCatalogCompletedInboxDuplicates'
       )
   );
