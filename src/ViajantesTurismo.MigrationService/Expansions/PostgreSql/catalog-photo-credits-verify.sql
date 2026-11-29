WITH expected(table_name, column_name, type_name, not_null) AS (
    VALUES
        ('PhotoCreditAuditRecords', 'Id', 'uuid', true),
        ('PhotoCreditAuditRecords', 'ImageId', 'uuid', true),
        ('PhotoCreditAuditRecords', 'Operation', 'character varying(32)', true),
        ('PhotoCreditAuditRecords', 'ActorId', 'character varying(256)', true),
        ('PhotoCreditAuditRecords', 'OccurredAt', 'timestamp with time zone', true),
        ('PhotoCredits', 'ImageId', 'uuid', true),
        ('PhotoCredits', 'CreatorName', 'character varying(256)', true),
        ('PhotoCredits', 'CreatorKind', 'character varying(32)', true),
        ('PhotoCredits', 'WorkTitle', 'character varying(256)', false),
        ('PhotoCredits', 'SourceUrl', 'character varying(2048)', false),
        ('PhotoCredits', 'License', 'character varying(32)', true),
        ('PhotoCredits', 'LicenseTermsUrl', 'character varying(2048)', false),
        ('PhotoCredits', 'Status', 'character varying(32)', true)
),
expected_keys(table_name, constraint_name, definition) AS (
    VALUES
        ('PhotoCreditAuditRecords', 'PK_PhotoCreditAuditRecords', 'PRIMARY KEY ("Id")'),
        ('PhotoCredits', 'PK_PhotoCredits', 'PRIMARY KEY ("ImageId")')
),
expected_indexes(table_name, index_name, definition) AS (
    VALUES
        ('PhotoCreditAuditRecords', 'PK_PhotoCreditAuditRecords',
            'CREATE UNIQUE INDEX "PK_PhotoCreditAuditRecords" ON public."PhotoCreditAuditRecords" USING btree ("Id")'),
        ('PhotoCreditAuditRecords', 'IX_PhotoCreditAuditRecords_ImageId_OccurredAt_Id',
            'CREATE INDEX "IX_PhotoCreditAuditRecords_ImageId_OccurredAt_Id" ON public."PhotoCreditAuditRecords" '
                || 'USING btree ("ImageId", "OccurredAt", "Id")'),
        ('PhotoCredits', 'PK_PhotoCredits',
            'CREATE UNIQUE INDEX "PK_PhotoCredits" ON public."PhotoCredits" USING btree ("ImageId")'),
        ('PhotoCredits', 'IX_PhotoCredits_Status',
            'CREATE INDEX "IX_PhotoCredits_Status" ON public."PhotoCredits" USING btree ("Status")')
),
credit_tables AS (
    SELECT relation.oid, relation.relname::text AS table_name
    FROM pg_catalog.pg_class AS relation
    JOIN pg_catalog.pg_namespace AS relation_schema ON relation_schema.oid = relation.relnamespace
    WHERE relation_schema.nspname = 'public'
      AND relation.relname IN ('PhotoCreditAuditRecords', 'PhotoCredits')
      AND relation.relkind = 'r'
),
actual AS (
    SELECT credit_tables.table_name,
        credit_column.attname::text AS column_name,
        pg_catalog.format_type(credit_column.atttypid, credit_column.atttypmod) AS type_name,
        credit_column.attnotnull AS not_null
    FROM credit_tables
    JOIN pg_catalog.pg_attribute AS credit_column ON credit_column.attrelid = credit_tables.oid
    WHERE credit_column.attnum > 0
      AND NOT credit_column.attisdropped
      AND NOT credit_column.atthasdef
),
actual_keys AS (
    SELECT credit_tables.table_name,
        key_constraint.conname::text AS constraint_name,
        pg_catalog.pg_get_constraintdef(key_constraint.oid) AS definition
    FROM credit_tables
    JOIN pg_catalog.pg_constraint AS key_constraint ON key_constraint.conrelid = credit_tables.oid
    WHERE key_constraint.contype = 'p' AND key_constraint.convalidated
),
actual_indexes AS (
    SELECT credit_tables.table_name,
        index_relation.relname::text AS index_name,
        pg_catalog.pg_get_indexdef(definition.indexrelid) AS definition
    FROM credit_tables
    JOIN pg_catalog.pg_index AS definition ON definition.indrelid = credit_tables.oid
    JOIN pg_catalog.pg_class AS index_relation ON index_relation.oid = definition.indexrelid
    WHERE definition.indisvalid AND definition.indisready AND definition.indislive
)
SELECT (SELECT count(*) = 2 FROM credit_tables)
    AND (SELECT count(*) = 13 FROM pg_catalog.pg_attribute AS credit_column
        JOIN credit_tables ON credit_tables.oid = credit_column.attrelid
        WHERE credit_column.attnum > 0 AND NOT credit_column.attisdropped)
    AND NOT EXISTS (
        SELECT table_name, column_name, type_name, not_null FROM expected
        EXCEPT SELECT table_name, column_name, type_name, not_null FROM actual
    )
    AND (SELECT count(*) = 2 FROM pg_catalog.pg_constraint AS key_constraint
        JOIN credit_tables ON credit_tables.oid = key_constraint.conrelid
        -- PostgreSQL 18 also records NOT NULL constraints here; attnotnull above already checks them.
        WHERE key_constraint.contype <> 'n')
    AND NOT EXISTS (
        SELECT table_name, constraint_name, definition FROM expected_keys
        EXCEPT SELECT table_name, constraint_name, definition FROM actual_keys
    )
    AND (SELECT count(*) = 4 FROM pg_catalog.pg_index AS definition
        JOIN credit_tables ON credit_tables.oid = definition.indrelid)
    AND NOT EXISTS (
        SELECT table_name, index_name, definition FROM expected_indexes
        EXCEPT SELECT table_name, index_name, definition FROM actual_indexes
    )
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261129003212_AddCatalogPhotoCredits'
    );
