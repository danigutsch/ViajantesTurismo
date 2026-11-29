SELECT EXISTS (
        SELECT 1
        FROM pg_catalog.pg_class AS relation
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'disposition_hold'
          AND relation.relname = 'release_requests'
          AND relation.relkind = 'r'
    )
    AND EXISTS (
        SELECT 1
        FROM pg_catalog.pg_index AS definition
        JOIN pg_catalog.pg_class AS index_relation ON index_relation.oid = definition.indexrelid
        JOIN pg_catalog.pg_class AS relation ON relation.oid = definition.indrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        JOIN pg_catalog.pg_attribute AS hold_column
            ON hold_column.attrelid = relation.oid AND hold_column.attnum = definition.indkey[0]
        WHERE namespace.nspname = 'disposition_hold'
          AND relation.relname = 'release_requests'
          AND index_relation.relname = 'IX_release_requests_HoldId_Pending'
          AND definition.indisunique AND definition.indisvalid AND definition.indisready
          AND definition.indnatts = 1
          AND hold_column.attname = 'HoldId'
          AND pg_catalog.pg_get_expr(definition.indpred, definition.indrelid) = '("ApprovedAt" IS NULL)'
    )
    AND (
        SELECT count(*) = 4
        FROM pg_catalog.pg_attribute AS required_column
        JOIN pg_catalog.pg_class AS relation ON relation.oid = required_column.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'disposition_hold'
          AND relation.relname = 'release_requests'
          AND required_column.attname IN ('HoldId', 'ProposedBy', 'ReasonCode', 'RequestActiveStaffCount')
          AND required_column.attnotnull AND NOT required_column.attisdropped
    )
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261128182002_AddDocumentHoldReleaseRequests'
    );
