WITH expected(column_name, type_name) AS (
    VALUES
        ('RequestId', 'uuid'),
        ('Action', 'character varying(64)'),
        ('EventId', 'character varying(256)'),
        ('ActorId', 'character varying(128)'),
        ('Reason', 'character varying(500)'),
        ('OccurredAtUtc', 'timestamp with time zone')
),
audit AS (
    SELECT relation.oid
    FROM pg_catalog.pg_class AS relation
    JOIN pg_catalog.pg_namespace AS relation_schema ON relation_schema.oid = relation.relnamespace
    WHERE relation_schema.nspname = 'operations'
      AND relation.relname = 'messaging_control_audit'
      AND relation.relkind = 'r'
),
actual AS (
    SELECT audit_column.attname::text AS column_name,
        pg_catalog.format_type(audit_column.atttypid, audit_column.atttypmod) AS type_name
    FROM audit
    JOIN pg_catalog.pg_attribute AS audit_column ON audit_column.attrelid = audit.oid
    WHERE audit_column.attnum > 0
      AND NOT audit_column.attisdropped
      AND audit_column.attnotnull
      AND NOT audit_column.atthasdef
)
SELECT (SELECT count(*) = 1 FROM audit)
    AND (SELECT count(*) = 6 FROM pg_catalog.pg_attribute AS audit_column
        JOIN audit ON audit.oid = audit_column.attrelid
        WHERE audit_column.attnum > 0 AND NOT audit_column.attisdropped)
    AND NOT EXISTS (SELECT column_name, type_name FROM expected EXCEPT SELECT column_name, type_name FROM actual)
    AND EXISTS (
        SELECT 1
        FROM pg_catalog.pg_constraint AS key_constraint
        JOIN audit ON audit.oid = key_constraint.conrelid
        WHERE key_constraint.conname = 'PK_messaging_control_audit'
          AND key_constraint.contype = 'p'
          AND key_constraint.convalidated
          AND pg_catalog.pg_get_constraintdef(key_constraint.oid) = 'PRIMARY KEY ("RequestId")'
    )
    AND EXISTS (
        SELECT 1
        FROM pg_catalog.pg_index AS definition
        JOIN audit ON audit.oid = definition.indrelid
        JOIN pg_catalog.pg_class AS index_relation ON index_relation.oid = definition.indexrelid
        WHERE index_relation.relname = 'IX_messaging_control_audit_EventId_OccurredAtUtc'
          AND definition.indisvalid AND definition.indisready AND definition.indislive
          AND pg_catalog.pg_get_indexdef(definition.indexrelid) = 'CREATE INDEX "IX_messaging_control_audit_EventId_OccurredAtUtc" '
              || 'ON operations.messaging_control_audit USING btree ("EventId", "OccurredAtUtc")'
    )
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261128233009_AddMessagingControlAudit'
    );
