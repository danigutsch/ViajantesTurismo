WITH expected_columns(table_name, column_name, not_null) AS (
    VALUES
        ('DocumentLineages', 'BookingId', false),
        ('DocumentLineages', 'TourId', false),
        ('DocumentDrafts', 'BookingId', false),
        ('DocumentDrafts', 'TourId', false),
        ('DocumentAuditRecords', 'TourId', false)
),
expected_indexes(table_name, index_name, column_names) AS (
    VALUES
        ('DocumentLineages', 'UX_DocumentLineages_TourId_Type', ARRAY['TourId', 'Type']),
        ('DocumentDrafts', 'UX_DocumentDrafts_TourId_Type_Revision', ARRAY['TourId', 'Type', 'Revision'])
),
expected_checks(table_name, constraint_name) AS (
    VALUES
        ('DocumentLineages', 'CK_DocumentLineages_BookingOrTour'),
        ('DocumentDrafts', 'CK_DocumentDrafts_BookingOrTour')
)
SELECT (
        SELECT count(*)
        FROM expected_columns
        JOIN pg_catalog.pg_namespace AS relation_schema ON relation_schema.nspname = 'public'
        JOIN pg_catalog.pg_class AS relation
            ON relation.relnamespace = relation_schema.oid AND relation.relname = expected_columns.table_name
        JOIN pg_catalog.pg_attribute AS source_column
            ON source_column.attrelid = relation.oid AND source_column.attname = expected_columns.column_name
        WHERE relation.relkind = 'r'
            AND source_column.attnum > 0
            AND NOT source_column.attisdropped
            AND source_column.atttypid = 'pg_catalog.uuid'::pg_catalog.regtype
            AND source_column.attnotnull = expected_columns.not_null
            AND NOT source_column.atthasdef
    ) = 5
    AND (
        SELECT count(*)
        FROM expected_indexes
        JOIN pg_catalog.pg_namespace AS relation_schema ON relation_schema.nspname = 'public'
        JOIN pg_catalog.pg_class AS relation
            ON relation.relnamespace = relation_schema.oid AND relation.relname = expected_indexes.table_name
        JOIN pg_catalog.pg_class AS index_relation
            ON index_relation.relnamespace = relation_schema.oid AND index_relation.relname = expected_indexes.index_name
        JOIN pg_catalog.pg_index AS definition
            ON definition.indexrelid = index_relation.oid AND definition.indrelid = relation.oid
        JOIN pg_catalog.pg_am AS access_method ON access_method.oid = index_relation.relam
        WHERE relation.relkind = 'r'
            AND access_method.amname = 'btree'
            AND definition.indisunique
            AND definition.indisvalid AND definition.indisready AND definition.indislive
            AND definition.indpred IS NULL AND definition.indexprs IS NULL
            AND definition.indnatts = pg_catalog.cardinality(expected_indexes.column_names)
            AND NOT EXISTS (
                SELECT 1
                FROM pg_catalog.unnest(definition.indkey) WITH ORDINALITY AS key_column(attribute_number, ordinal)
                LEFT JOIN pg_catalog.pg_attribute AS indexed_column
                    ON indexed_column.attrelid = relation.oid AND indexed_column.attnum = key_column.attribute_number
                WHERE indexed_column.attname::text IS DISTINCT FROM expected_indexes.column_names[key_column.ordinal::integer]
            )
    ) = 2
    AND (
        SELECT count(*)
        FROM expected_checks
        JOIN pg_catalog.pg_namespace AS relation_schema ON relation_schema.nspname = 'public'
        JOIN pg_catalog.pg_class AS relation
            ON relation.relnamespace = relation_schema.oid AND relation.relname = expected_checks.table_name
        JOIN pg_catalog.pg_constraint AS check_constraint
            ON check_constraint.conrelid = relation.oid AND check_constraint.conname = expected_checks.constraint_name
        WHERE check_constraint.contype = 'c'
            AND check_constraint.convalidated
            AND pg_catalog.pg_get_constraintdef(check_constraint.oid)
                = 'CHECK ((("BookingId" IS NULL) <> ("TourId" IS NULL)))'
    ) = 2
    AND EXISTS (
        SELECT 1
        FROM pg_catalog.pg_proc AS function_definition
        JOIN pg_catalog.pg_namespace AS function_schema ON function_schema.oid = function_definition.pronamespace
        WHERE function_schema.nspname = 'public'
            AND function_definition.proname = 'EnforceDocumentDraftBookingEligibility'
            AND pg_catalog.strpos(function_definition.prosrc, 'IF NEW."BookingId" IS NULL THEN') > 0
    )
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261128213641_AddTourScopedDocuments'
    );
