SELECT EXISTS (
        SELECT 1
        FROM pg_catalog.pg_class AS relation
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'branding_projection'
          AND relation.relname = 'recovery_actions'
          AND relation.relkind = 'r'
    )
    AND EXISTS (
        SELECT 1
        FROM pg_catalog.pg_constraint AS definition
        JOIN pg_catalog.pg_class AS relation ON relation.oid = definition.conrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        JOIN pg_catalog.pg_attribute AS key_column
            ON key_column.attrelid = relation.oid AND key_column.attnum = definition.conkey[1]
        WHERE namespace.nspname = 'branding_projection'
          AND relation.relname = 'recovery_actions'
          AND definition.conname = 'PK_recovery_actions'
          AND definition.contype = 'p'
          AND pg_catalog.cardinality(definition.conkey) = 1
          AND key_column.attname = 'RequestId'
    )
    AND (
        SELECT count(*) = 5
        FROM pg_catalog.pg_attribute AS required_column
        JOIN pg_catalog.pg_class AS relation ON relation.oid = required_column.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'branding_projection'
          AND relation.relname = 'recovery_actions'
          AND required_column.attname IN ('RequestId', 'Kind', 'ActorId', 'Reason', 'OccurredAt')
          AND required_column.attnotnull AND NOT required_column.attisdropped
    )
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261128192043_AddBrandingRecoveryActions'
    );
