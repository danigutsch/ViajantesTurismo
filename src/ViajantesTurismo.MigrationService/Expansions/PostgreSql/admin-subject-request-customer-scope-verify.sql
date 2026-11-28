SELECT (
        SELECT count(*) = 3
        FROM pg_catalog.pg_attribute AS outcome_column
        JOIN pg_catalog.pg_class AS relation ON relation.oid = outcome_column.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'privacy'
          AND relation.relname = 'subject_requests'
          AND relation.relkind = 'r'
          AND outcome_column.attnum > 0
          AND NOT outcome_column.attisdropped
          AND NOT outcome_column.attnotnull
          AND NOT outcome_column.atthasdef
          AND (
              (outcome_column.attname = 'CustomerAnonymized'
                  AND outcome_column.atttypid = 'pg_catalog.bool'::pg_catalog.regtype)
              OR (outcome_column.attname IN ('ErasedBookingNoteCount', 'RestrictedFinancialRecordCount')
                  AND outcome_column.atttypid = 'pg_catalog.int4'::pg_catalog.regtype))
    )
    AND EXISTS (
        SELECT 1
        FROM pg_catalog.pg_attribute AS anonymized_at
        JOIN pg_catalog.pg_class AS relation ON relation.oid = anonymized_at.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'public'
          AND relation.relname = 'Customers'
          AND relation.relkind = 'r'
          AND anonymized_at.attname = 'AnonymizedAt'
          AND anonymized_at.attnum > 0
          AND NOT anonymized_at.attisdropped
          AND anonymized_at.atttypid = 'pg_catalog.timestamptz'::pg_catalog.regtype
          AND NOT anonymized_at.attnotnull
          AND NOT anonymized_at.atthasdef
    )
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261128221619_AddSubjectRequestCustomerScope'
    );
