WITH expected_columns(table_name, column_name, type_name, not_null) AS (
    VALUES
        ('entries', 'Id', 'uuid', true),
        ('entries', 'Kind', 'character varying(32)', true),
        ('entries', 'TargetId', 'uuid', true),
        ('entries', 'DocumentLineageId', 'uuid', false),
        ('entries', 'OccurredAt', 'timestamp with time zone', true),
        ('entries', 'HoldBasis', 'character varying(48)', false),
        ('entries', 'PurposeCode', 'character varying(128)', false),
        ('entries', 'AuthorityReference', 'character varying(128)', false),
        ('entries', 'ActorId', 'character varying(128)', false),
        ('entries', 'ReasonCode', 'character varying(128)', false),
        ('entries', 'EffectiveFrom', 'timestamp with time zone', false),
        ('entries', 'ReviewDueAt', 'timestamp with time zone', false),
        ('entries', 'ExpiresAt', 'timestamp with time zone', false),
        ('watermarks', 'Id', 'uuid', true),
        ('watermarks', 'CompleteThrough', 'timestamp with time zone', true),
        ('watermarks', 'RecordedBy', 'character varying(128)', true),
        ('watermarks', 'RecordedAt', 'timestamp with time zone', true)
),
expected_constraints(table_name, constraint_name, constraint_type) AS (
    VALUES
        ('entries', 'PK_entries', 'p'),
        ('entries', 'CK_entries_HoldChangeAttributed', 'c'),
        ('entries', 'CK_entries_HoldPlacementComplete', 'c'),
        ('watermarks', 'PK_watermarks', 'p')
),
expected_indexes(table_name, index_name, column_name) AS (
    VALUES
        ('entries', 'IX_entries_OccurredAt', 'OccurredAt'),
        ('watermarks', 'IX_watermarks_CompleteThrough', 'CompleteThrough')
),
expected_triggers(table_name, trigger_name, trigger_type) AS (
    VALUES
        -- 27 is BEFORE, FOR EACH ROW, DELETE and UPDATE; 34 is BEFORE, FOR EACH STATEMENT and TRUNCATE.
        ('entries', 'TR_entries_AppendOnly', 27),
        ('entries', 'TR_entries_RejectTruncate', 34),
        ('watermarks', 'TR_watermarks_AppendOnly', 27),
        ('watermarks', 'TR_watermarks_RejectTruncate', 34)
),
history_table AS (
    SELECT relation.oid, relation.relname::text AS table_name
    FROM pg_catalog.pg_class AS relation
    JOIN pg_catalog.pg_namespace AS relation_schema ON relation_schema.oid = relation.relnamespace
    WHERE relation_schema.nspname = 'disposition_history'
      AND relation.relname IN ('entries', 'watermarks')
      AND relation.relkind = 'r'
),
guard_function AS (
    SELECT function_definition.oid
    FROM pg_catalog.pg_proc AS function_definition
    JOIN pg_catalog.pg_namespace AS function_schema ON function_schema.oid = function_definition.pronamespace
    WHERE function_schema.nspname = 'disposition_history'
      AND function_definition.proname = 'reject_history_mutation'
      AND function_definition.prorettype = 'pg_catalog.trigger'::pg_catalog.regtype
      AND pg_catalog.strpos(function_definition.prosrc, 'Document disposition history is append-only.') > 0
)
SELECT (SELECT count(*) = 2 FROM history_table)
    AND (SELECT count(*) = 17
        FROM pg_catalog.pg_attribute AS history_column
        JOIN history_table ON history_table.oid = history_column.attrelid
        WHERE history_column.attnum > 0 AND NOT history_column.attisdropped)
    AND (SELECT count(*) = 17
        FROM expected_columns
        JOIN history_table ON history_table.table_name = expected_columns.table_name
        JOIN pg_catalog.pg_attribute AS history_column
            ON history_column.attrelid = history_table.oid AND history_column.attname = expected_columns.column_name
        WHERE history_column.attnum > 0
          AND NOT history_column.attisdropped
          AND NOT history_column.atthasdef
          AND history_column.attnotnull = expected_columns.not_null
          AND pg_catalog.format_type(history_column.atttypid, history_column.atttypmod) = expected_columns.type_name)
    AND (SELECT count(*) = 4
        FROM pg_catalog.pg_constraint AS history_constraint
        JOIN history_table ON history_table.oid = history_constraint.conrelid
        WHERE history_constraint.contype <> 'n')
    AND (SELECT count(*) = 4
        FROM expected_constraints
        JOIN history_table ON history_table.table_name = expected_constraints.table_name
        JOIN pg_catalog.pg_constraint AS history_constraint
            ON history_constraint.conrelid = history_table.oid AND history_constraint.conname = expected_constraints.constraint_name
        WHERE history_constraint.contype::text = expected_constraints.constraint_type
          AND history_constraint.convalidated)
    AND (SELECT count(*) = 2
        FROM expected_indexes
        JOIN history_table ON history_table.table_name = expected_indexes.table_name
        JOIN pg_catalog.pg_class AS index_relation ON index_relation.relname = expected_indexes.index_name
        JOIN pg_catalog.pg_index AS definition
            ON definition.indexrelid = index_relation.oid AND definition.indrelid = history_table.oid
        JOIN pg_catalog.pg_attribute AS indexed_column
            ON indexed_column.attrelid = history_table.oid AND indexed_column.attnum = definition.indkey[0]
        WHERE definition.indisvalid AND definition.indisready AND definition.indislive
          AND NOT definition.indisunique
          AND definition.indnatts = 1
          AND definition.indpred IS NULL AND definition.indexprs IS NULL
          AND indexed_column.attname = expected_indexes.column_name)
    AND (SELECT count(*) = 1 FROM guard_function)
    AND (SELECT count(*) = 4
        FROM pg_catalog.pg_trigger AS history_trigger
        JOIN history_table ON history_table.oid = history_trigger.tgrelid
        WHERE NOT history_trigger.tgisinternal)
    AND (SELECT count(*) = 4
        FROM expected_triggers
        JOIN history_table ON history_table.table_name = expected_triggers.table_name
        JOIN pg_catalog.pg_trigger AS history_trigger
            ON history_trigger.tgrelid = history_table.oid AND history_trigger.tgname = expected_triggers.trigger_name
        JOIN guard_function ON guard_function.oid = history_trigger.tgfoid
        WHERE NOT history_trigger.tgisinternal
          AND history_trigger.tgenabled = 'O'
          AND history_trigger.tgtype::integer = expected_triggers.trigger_type)
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261129030158_AddDocumentDispositionHistory'
    );
