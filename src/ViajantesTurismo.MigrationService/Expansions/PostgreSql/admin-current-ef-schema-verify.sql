SELECT pg_catalog.to_regprocedure('public.unaccent(text)') IS NOT NULL
   AND EXISTS (
       SELECT 1
       FROM pg_catalog.pg_extension AS extension
       JOIN pg_catalog.pg_namespace AS schema ON schema.oid = extension.extnamespace
       WHERE extension.extname = 'unaccent' AND schema.nspname = 'public')
   AND EXISTS (
       SELECT 1
       FROM pg_catalog.pg_index AS definition
       JOIN pg_catalog.pg_class AS index_relation ON index_relation.oid = definition.indexrelid
       JOIN pg_catalog.pg_am AS method ON method.oid = index_relation.relam
       WHERE definition.indexrelid = pg_catalog.to_regclass('public."IX_PaymentAudits_TargetId_Sequence"')
         AND definition.indrelid = pg_catalog.to_regclass('public."PaymentAudits"')
         AND method.amname = 'btree'
         AND definition.indislive AND definition.indisready AND definition.indisvalid
         AND NOT definition.indisunique
         AND definition.indnatts = 2 AND definition.indnkeyatts = 2
         AND pg_catalog.pg_get_indexdef(definition.indexrelid, 1, true) = '"TargetId"'
         AND pg_catalog.pg_get_indexdef(definition.indexrelid, 2, true) = '"Sequence"'
         AND pg_catalog.pg_index_column_has_property(definition.indexrelid, 1, 'desc') IS FALSE
         AND pg_catalog.pg_index_column_has_property(definition.indexrelid, 2, 'desc') IS FALSE
         AND pg_catalog.pg_index_column_has_property(definition.indexrelid, 1, 'nulls_first') IS FALSE
         AND pg_catalog.pg_index_column_has_property(definition.indexrelid, 2, 'nulls_first') IS FALSE
         AND definition.indexprs IS NULL AND definition.indpred IS NULL)
   AND (
       SELECT count(*) = 2
       FROM public."__EFMigrationsHistory"
       WHERE "MigrationId" IN (
           '20261123115144_AddCustomerOptionSearchUnaccent',
           '20261123164511_IndexPaymentAuditsByTargetAndSequence'));
