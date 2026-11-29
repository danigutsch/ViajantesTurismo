SELECT (
        SELECT count(*) = 2 AND pg_catalog.bool_and(relation.relkind = 'r')
        FROM pg_catalog.pg_class AS relation
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'staff'
          AND relation.relname IN ('members', 'directory_audit')
    )
    AND EXISTS (
        SELECT 1
        FROM pg_catalog.pg_index AS definition
        JOIN pg_catalog.pg_class AS index_relation ON index_relation.oid = definition.indexrelid
        JOIN pg_catalog.pg_class AS relation ON relation.oid = definition.indrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        JOIN pg_catalog.pg_attribute AS subject_column
            ON subject_column.attrelid = relation.oid AND subject_column.attnum = definition.indkey[0]
        WHERE namespace.nspname = 'staff'
          AND relation.relname = 'members'
          AND index_relation.relname = 'IX_members_SubjectId'
          AND definition.indisunique AND definition.indisvalid AND definition.indisready
          AND definition.indnatts = 1 AND definition.indpred IS NULL
          AND subject_column.attname = 'SubjectId'
    )
    AND (
        SELECT count(*) = 3
        FROM pg_catalog.pg_attribute AS audit_column
        JOIN pg_catalog.pg_class AS relation ON relation.oid = audit_column.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'staff'
          AND relation.relname = 'directory_audit'
          AND audit_column.attname IN ('MemberId', 'ActorId', 'ActiveStaffCount')
          AND audit_column.attnotnull AND NOT audit_column.attisdropped
    )
    AND NOT EXISTS (
        SELECT 1
        FROM pg_catalog.pg_attribute AS audit_column
        JOIN pg_catalog.pg_class AS relation ON relation.oid = audit_column.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'staff'
          AND relation.relname = 'directory_audit'
          AND audit_column.attname IN ('DisplayName', 'SubjectId')
    )
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261128173242_AddStaffDirectory'
    );
