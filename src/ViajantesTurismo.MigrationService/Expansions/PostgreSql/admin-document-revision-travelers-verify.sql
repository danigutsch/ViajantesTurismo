SELECT EXISTS (
        SELECT 1
        FROM pg_catalog.pg_attribute AS travelers
        JOIN pg_catalog.pg_class AS relation ON relation.oid = travelers.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        JOIN pg_catalog.pg_attrdef AS default_value
            ON default_value.adrelid = travelers.attrelid AND default_value.adnum = travelers.attnum
        WHERE namespace.nspname = 'public'
          AND relation.relname = 'DocumentDrafts'
          AND relation.relkind = 'r'
          AND travelers.attname = 'TravelerCustomerIds'
          AND travelers.attnum > 0
          AND NOT travelers.attisdropped
          AND travelers.atttypid = 'pg_catalog.uuid[]'::pg_catalog.regtype
          AND travelers.attnotnull
          AND travelers.atthasdef
          AND travelers.attgenerated = ''
          AND pg_catalog.pg_get_expr(default_value.adbin, default_value.adrelid) = 'ARRAY[]::uuid[]'
    )
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261129231901_RecordDocumentRevisionTravelers'
    );
