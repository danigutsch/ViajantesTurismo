WITH history_table AS (
    SELECT relation.oid
    FROM pg_catalog.pg_class AS relation
    JOIN pg_catalog.pg_namespace AS relation_schema ON relation_schema.oid = relation.relnamespace
    WHERE relation_schema.nspname = 'disposition_history'
      AND relation.relname = 'entries'
      AND relation.relkind = 'r'
),
lineage_table AS (
    SELECT relation.oid
    FROM pg_catalog.pg_class AS relation
    JOIN pg_catalog.pg_namespace AS relation_schema ON relation_schema.oid = relation.relnamespace
    WHERE relation_schema.nspname = 'public'
      AND relation.relname = 'DocumentLineages'
      AND relation.relkind = 'r'
),
finalization_check AS (
    SELECT pg_catalog.pg_get_constraintdef(history_constraint.oid) AS definition
    FROM pg_catalog.pg_constraint AS history_constraint
    JOIN history_table ON history_table.oid = history_constraint.conrelid
    WHERE history_constraint.conname = 'CK_entries_RevisionFinalizedNamed'
      AND history_constraint.contype = 'c'
      AND history_constraint.convalidated
)
SELECT (SELECT count(*) = 1 FROM history_table)
    AND (SELECT count(*) = 1 FROM lineage_table)
    AND (SELECT count(*) = 18
        FROM pg_catalog.pg_attribute AS history_column
        JOIN history_table ON history_table.oid = history_column.attrelid
        WHERE history_column.attnum > 0 AND NOT history_column.attisdropped)
    AND (SELECT count(*) = 1
        FROM pg_catalog.pg_attribute AS history_column
        JOIN history_table ON history_table.oid = history_column.attrelid
        WHERE history_column.attname = 'ContentSha256'
          AND history_column.attnum > 0
          AND NOT history_column.attisdropped
          AND NOT history_column.attnotnull
          AND NOT history_column.atthasdef
          AND pg_catalog.format_type(history_column.atttypid, history_column.atttypmod) = 'character varying(64)')
    AND (SELECT count(*) = 1
        FROM pg_catalog.pg_attribute AS lineage_column
        JOIN lineage_table ON lineage_table.oid = lineage_column.attrelid
        WHERE lineage_column.attname = 'RegenerationRequiredRevisionId'
          AND lineage_column.attnum > 0
          AND NOT lineage_column.attisdropped
          AND NOT lineage_column.attnotnull
          AND NOT lineage_column.atthasdef
          AND pg_catalog.format_type(lineage_column.atttypid, lineage_column.atttypmod) = 'uuid')
    AND (SELECT count(*) = 6
        FROM pg_catalog.pg_constraint AS history_constraint
        JOIN history_table ON history_table.oid = history_constraint.conrelid
        WHERE history_constraint.contype <> 'n')
    AND (SELECT count(*) = 1
        FROM finalization_check
        WHERE pg_catalog.strpos(finalization_check.definition, '''RevisionFinalized''') > 0
          AND pg_catalog.strpos(finalization_check.definition, '"DocumentLineageId" IS NOT NULL') > 0
          AND pg_catalog.strpos(finalization_check.definition, '"ContentSha256" IS NOT NULL') > 0
          AND pg_catalog.strpos(finalization_check.definition, '"ReasonCode" IS NOT NULL') > 0)
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261130021754_AddDocumentFinalizationHistory'
    );
