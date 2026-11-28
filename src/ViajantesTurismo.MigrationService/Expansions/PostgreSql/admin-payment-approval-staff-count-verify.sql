SELECT EXISTS (
        SELECT 1
        FROM pg_catalog.pg_attribute AS staff_count
        JOIN pg_catalog.pg_class AS relation ON relation.oid = staff_count.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'public'
          AND relation.relname = 'PaymentAudits'
          AND relation.relkind = 'r'
          AND staff_count.attname = 'ActiveStaffCount'
          AND staff_count.attnum > 0
          AND NOT staff_count.attisdropped
          AND staff_count.atttypid = 'pg_catalog.int4'::pg_catalog.regtype
          AND NOT staff_count.attnotnull
          AND NOT staff_count.atthasdef
    )
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261128175136_RecordPaymentApprovalStaffCount'
    );
