WITH history_table AS (
    SELECT relation.oid
    FROM pg_catalog.pg_class AS relation
    JOIN pg_catalog.pg_namespace AS relation_schema ON relation_schema.oid = relation.relnamespace
    WHERE relation_schema.nspname = 'disposition_history'
      AND relation.relname = 'entries'
      AND relation.relkind = 'r'
),
expected_columns(column_name, type_name) AS (
    VALUES
        ('ActiveStaffCount', 'integer'),
        ('ReleaseRequestId', 'uuid')
),
request_check AS (
    SELECT pg_catalog.pg_get_constraintdef(history_constraint.oid) AS definition
    FROM pg_catalog.pg_constraint AS history_constraint
    JOIN history_table ON history_table.oid = history_constraint.conrelid
    WHERE history_constraint.conname = 'CK_entries_HoldReleaseRequestNamed'
      AND history_constraint.contype = 'c'
      AND history_constraint.convalidated
)
SELECT (SELECT count(*) = 1 FROM history_table)
    AND (SELECT count(*) = 17
        FROM pg_catalog.pg_attribute AS history_column
        JOIN history_table ON history_table.oid = history_column.attrelid
        WHERE history_column.attnum > 0 AND NOT history_column.attisdropped)
    AND (SELECT count(*) = 2
        FROM expected_columns
        JOIN pg_catalog.pg_attribute AS history_column ON history_column.attname = expected_columns.column_name
        JOIN history_table ON history_table.oid = history_column.attrelid
        WHERE history_column.attnum > 0
          AND NOT history_column.attisdropped
          AND NOT history_column.attnotnull
          AND NOT history_column.atthasdef
          AND pg_catalog.format_type(history_column.atttypid, history_column.atttypmod) = expected_columns.type_name)
    AND (SELECT count(*) = 5
        FROM pg_catalog.pg_constraint AS history_constraint
        JOIN history_table ON history_table.oid = history_constraint.conrelid
        WHERE history_constraint.contype <> 'n')
    AND (SELECT count(*) = 1
        FROM request_check
        WHERE pg_catalog.strpos(request_check.definition, '''HoldReleaseProposed''') > 0
          AND pg_catalog.strpos(request_check.definition, '''HoldReleaseWithdrawn''') > 0
          AND pg_catalog.strpos(request_check.definition, '"DocumentLineageId" IS NOT NULL') > 0
          AND pg_catalog.strpos(request_check.definition, '"ActorId" IS NOT NULL') > 0
          AND pg_catalog.strpos(request_check.definition, '"ReleaseRequestId" IS NOT NULL') > 0
          AND pg_catalog.strpos(request_check.definition, '"ReasonCode" IS NOT NULL') > 0
          AND pg_catalog.strpos(request_check.definition, '"ActiveStaffCount" IS NOT NULL') > 0)
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261130014204_AddDocumentHoldReleaseRequestHistory'
    );
