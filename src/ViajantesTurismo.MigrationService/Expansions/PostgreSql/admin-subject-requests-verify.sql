SELECT (
        SELECT count(*) = 2 AND pg_catalog.bool_and(relation.relkind = 'r')
        FROM pg_catalog.pg_class AS relation
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'privacy'
          AND relation.relname IN ('subject_requests', 'subject_request_audit')
    )
    AND (
        SELECT count(*) = 8
        FROM pg_catalog.pg_attribute AS required_column
        JOIN pg_catalog.pg_class AS relation ON relation.oid = required_column.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'privacy'
          AND relation.relname = 'subject_requests'
          AND required_column.attname IN (
              'Id', 'Kind', 'SubjectCustomerId', 'CaseReference', 'ReceivedAt', 'OpenedBy', 'OpenedAt', 'Status')
          AND required_column.attnotnull AND NOT required_column.attisdropped
    )
    AND (
        SELECT count(*) = 3
        FROM pg_catalog.pg_attribute AS audit_column
        JOIN pg_catalog.pg_class AS relation ON relation.oid = audit_column.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'privacy'
          AND relation.relname = 'subject_request_audit'
          AND audit_column.attname IN ('CaseId', 'Action', 'ActorId')
          AND audit_column.attnotnull AND NOT audit_column.attisdropped
    )
    AND NOT EXISTS (
        SELECT 1
        FROM pg_catalog.pg_attribute AS audit_column
        JOIN pg_catalog.pg_class AS relation ON relation.oid = audit_column.attrelid
        JOIN pg_catalog.pg_namespace AS namespace ON namespace.oid = relation.relnamespace
        WHERE namespace.nspname = 'privacy'
          AND relation.relname = 'subject_request_audit'
          AND audit_column.attname IN ('CaseReference', 'VerificationReference', 'RejectionReasonCode', 'SubjectCustomerId')
    )
    AND EXISTS (
        SELECT 1
        FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261128220941_AddSubjectRequestCases'
    );
