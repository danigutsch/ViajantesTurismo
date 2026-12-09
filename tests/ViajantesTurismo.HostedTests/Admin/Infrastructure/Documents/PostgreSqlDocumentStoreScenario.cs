using PostgreSqlTestDatabase = SharedKernel.Npgsql.Testing.PostgreSqlTestDatabaseLease;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Idempotency;
using SharedKernel.Idempotency.EntityFrameworkCore;
using SharedKernel.IntegrationTesting;
using SharedKernel.Mediator;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Npgsql;
using SharedKernel.Results;
using SharedKernel.Testing;
using SharedKernel.Testing.Logging;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Documents.Maintenance;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Resources;
using ViajantesTurismo.Admin.Infrastructure;

namespace ViajantesTurismo.HostedTests.Admin.Infrastructure.Documents;

/// <summary>Runs document store behavior against a real PostgreSQL database.</summary>
internal sealed class PostgreSqlDocumentStoreScenario : IAsyncDisposable
{
    /// <summary>The synthetic replacement value used by the staff mutation scenario.</summary>
    public const string StaffOverride = "SYNTHETIC_STAFF_OVERRIDE_19AC";

    private readonly PostgreSqlTestDatabase database;
    private readonly string connectionString;

    private PostgreSqlDocumentStoreScenario(PostgreSqlTestDatabase database)
    {
        this.database = database;
        connectionString = database.ConnectionString;
    }

    /// <summary>Creates a scenario over a new fixture-issued database.</summary>
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned scenario owns and disposes the fixture-issued database.")]
    public static async ValueTask<PostgreSqlDocumentStoreScenario> Create(
        PostgreSqlTestServerFixture fixture,
        CancellationToken ct)
    {
        var database = await fixture.CreateDatabase(ct);
        return new PostgreSqlDocumentStoreScenario(database);
    }

    /// <summary>
    /// Creates a scenario over a new fixture-issued database that holds a file-level copy of this database as of now, the
    /// state a restore of a consistent backup taken now would recover.
    /// </summary>
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned scenario owns and disposes the fixture-issued copy.")]
    public async ValueTask<PostgreSqlDocumentStoreScenario> CaptureBackup(PostgreSqlTestServerFixture fixture, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        var copy = await fixture.CreateDatabase(ct);
        try
        {
            await ReplaceWithCopy(database, copy, ct);
        }
        catch
        {
            await copy.DisposeAsync();
            throw;
        }

        return new PostgreSqlDocumentStoreScenario(copy);
    }

    /// <summary>
    /// Replaces <paramref name="target" /> with a file-level copy of <paramref name="source" />. The copy keeps the
    /// target's fixture-issued name, so the target lease still drops it.
    /// </summary>
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "DROP and CREATE DATABASE take no parameters; both names are fixture-issued and checked against a strict pattern first.")]
    private static async Task ReplaceWithCopy(PostgreSqlTestDatabase source, PostgreSqlTestDatabase target, CancellationToken ct)
    {
        var sourceName = QuoteFixtureDatabaseName(source.DatabaseName);
        var targetName = QuoteFixtureDatabaseName(target.DatabaseName);
        NpgsqlConnection.ClearAllPools();
        var server = new NpgsqlConnectionStringBuilder(source.ConnectionString) { Database = "postgres", Pooling = false };
        await using var connection = new NpgsqlConnection(server.ConnectionString);
        await connection.OpenAsync(ct);
        await using (var terminate = new NpgsqlCommand(
            "SELECT count(pg_catalog.pg_terminate_backend(pid)) FROM pg_catalog.pg_stat_activity WHERE datname = $1 AND pid <> pg_catalog.pg_backend_pid();",
            connection))
        {
            terminate.Parameters.Add(new NpgsqlParameter<string> { TypedValue = source.DatabaseName });
            _ = await terminate.ExecuteScalarAsync(ct);
        }

        await using (var drop = new NpgsqlCommand($"DROP DATABASE {targetName} WITH (FORCE);", connection))
        {
            _ = await drop.ExecuteNonQueryAsync(ct);
        }

        await using var create = new NpgsqlCommand($"CREATE DATABASE {targetName} TEMPLATE {sourceName};", connection);
        _ = await create.ExecuteNonQueryAsync(ct);
    }

    private static string QuoteFixtureDatabaseName(string name) =>
        name.Length is > 0 and <= 63 && name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_')
            ? $"\"{name}\""
            : throw new InvalidOperationException("The fixture issued an unexpected database name.");

    /// <summary>Returns the ordered identifiers of the audit records that carry the infrastructure test data correlation.</summary>
    public async Task<Guid[]> GetSeededAuditIds(CancellationToken ct) =>
        [.. (await GetDocumentAuditsForCorrelation("9a3ca841b4354928861c660a6e4e1b99", ct)).Select(record => record.Id).Order()];

    /// <summary>Inserts one synthetic audit removal entry directly, bypassing the application.</summary>
    public async Task InsertDispositionEntry(CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var insert = new NpgsqlCommand("""
            INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt")
            VALUES ('0193f0c0-0000-7000-8000-000000000011', 'AuditRecordPurged', '0193f0c0-0000-7000-8000-000000000012', now());
            """, connection);
        _ = await insert.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Attempts every row and table mutation on both history tables and returns the SQL state of each refusal.</summary>
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Each statement is a fixed test SQL literal.")]
    public async Task<string[]> AttemptDispositionHistoryMutations(CancellationToken ct)
    {
        string[] mutations =
        [
            """UPDATE disposition_history.entries SET "TargetId" = '0193f0c0-0000-7000-8000-000000000013';""",
            "DELETE FROM disposition_history.entries;",
            "TRUNCATE disposition_history.entries;",
            """UPDATE disposition_history.watermarks SET "RecordedBy" = 'someone-else';""",
            "DELETE FROM disposition_history.watermarks;",
            "TRUNCATE disposition_history.watermarks;",
        ];
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        var states = new List<string>();
        foreach (var mutation in mutations)
        {
            await using var command = new NpgsqlCommand(mutation, connection);
            try
            {
                _ = await command.ExecuteNonQueryAsync(ct);
                states.Add("accepted");
            }
            catch (PostgresException refused)
            {
                states.Add(refused.SqlState);
            }
        }

        return [.. states];
    }

    /// <summary>Counts the rows of both history tables.</summary>
    public async Task<long> CountDispositionHistoryRows(CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var count = new NpgsqlCommand(
            "SELECT (SELECT count(*) FROM disposition_history.entries) + (SELECT count(*) FROM disposition_history.watermarks);", connection);
        return (long)(await count.ExecuteScalarAsync(ct))!;
    }

    /// <summary>Loads the disposition history entries in the order they occurred.</summary>
    public async ValueTask<DocumentDispositionEntry[]> GetDispositionEntries(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.DocumentDispositionEntries.AsNoTracking()
            .OrderBy(entry => entry.OccurredAt)
            .ThenBy(entry => entry.Id)
            .ToArrayAsync(ct);
    }

    /// <summary>Migrates the database, seeds confirmed bookings and stores the drafts grouped into lineages.</summary>
    public async ValueTask Seed(params DocumentDraft[] documents)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(TestContext.Current.CancellationToken);
        await SeedBookings(
            dbContext,
            documents.Select(document => document.BookingId!.Value),
            BookingStatus.Confirmed,
            TestContext.Current.CancellationToken);
        dbContext.DocumentLineages.AddRange(CreateLineages(documents));
        _ = await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Migrates the database, seeds confirmed bookings and stores the lineages.</summary>
    public async ValueTask Seed(params DocumentLineage[] lineages)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(TestContext.Current.CancellationToken);
        await SeedBookings(
            dbContext,
            lineages.Select(lineage => lineage.BookingId!.Value),
            BookingStatus.Confirmed,
            TestContext.Current.CancellationToken);
        dbContext.DocumentLineages.AddRange(lineages);
        _ = await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Runs the review command through the Admin transaction behavior and registered audit hook.</summary>
    public async ValueTask<Result> BeginReview(
        BeginDocumentReviewCommand command,
        CancellationToken ct) =>
        await BeginReview(command, NullLogger<AdminTransactionBehavior<BeginDocumentReviewCommand, Result>>.Instance, ct);

    /// <summary>Runs the review command and captures the transaction behavior's diagnostic logs.</summary>
    public async ValueTask<Result> BeginReview(
        BeginDocumentReviewCommand command,
        ILogger<AdminTransactionBehavior<BeginDocumentReviewCommand, Result>> logger,
        CancellationToken ct) =>
        await RunDocumentDecision<BeginDocumentReviewCommand, BeginDocumentReviewCommandHandler>(command, logger, ct);

    /// <summary>Runs the change decision through the Admin transaction behavior and registered audit hook.</summary>
    public async ValueTask<Result> DecideDocumentChanges(
        DocumentAuditOperation operation,
        Guid documentId,
        DocumentAuditContext auditContext,
        CancellationToken ct) => operation switch
        {
            DocumentAuditOperation.RequestChanges => await RunDocumentDecision<RequestDocumentChangesCommand, RequestDocumentChangesCommandHandler>(
                new RequestDocumentChangesCommand(documentId, auditContext),
                null,
                ct),
            DocumentAuditOperation.AcknowledgeChanges => await RunDocumentDecision<AcknowledgeDocumentChangesCommand, AcknowledgeDocumentChangesCommandHandler>(
                new AcknowledgeDocumentChangesCommand(documentId, auditContext),
                null,
                ct),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private async ValueTask<Result> RunDocumentDecision<TCommand, THandler>(
        TCommand command,
        ILogger<AdminTransactionBehavior<TCommand, Result>>? logger,
        CancellationToken ct)
        where TCommand : DocumentRejectionAuditedCommand
        where THandler : class, ICommandHandler<TCommand, Result> =>
        await RunDocumentCommand<TCommand, THandler, Result>(command, logger, ct);

    private async ValueTask<TResponse> RunDocumentCommand<TCommand, THandler, TResponse>(
        TCommand command,
        ILogger<AdminTransactionBehavior<TCommand, TResponse>>? logger,
        CancellationToken ct)
        where TCommand : DocumentRejectionAuditedCommand<TResponse>
        where THandler : class, ICommandHandler<TCommand, TResponse>
        where TResponse : struct, IResultLike<TResponse>
    {
        using var host = CreateDocumentCommandHost(static services => services.AddScoped<THandler>());
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var handler = services.GetRequiredService<THandler>();
        var behavior = new AdminTransactionBehavior<TCommand, TResponse>(
            services.GetRequiredService<DbContext>(),
            services.GetRequiredService<IServiceScopeFactory>(),
            logger ?? NullLogger<AdminTransactionBehavior<TCommand, TResponse>>.Instance);
        return await behavior.Handle(command, () => handler.Handle(command, ct), ct);
    }

    /// <summary>Runs a staff mutation through the Admin transaction behavior and registered audit hook.</summary>
    public async ValueTask<Result> MutateDocument(
        DocumentAuditOperation operation,
        Guid documentId,
        DocumentAuditContext auditContext,
        DocumentVoidReason voidReason,
        CancellationToken ct) => operation switch
        {
            DocumentAuditOperation.UpdateField => await UpdateField(new UpdateDocumentFieldCommand(documentId, "greeting", StaffOverride, auditContext), ct),
            DocumentAuditOperation.Approve => await RunDocumentDecision<ApproveDocumentCommand, ApproveDocumentCommandHandler>(
                new ApproveDocumentCommand(documentId, auditContext), null, ct),
            DocumentAuditOperation.Finalize => await RunDocumentDecision<FinalizeDocumentCommand, FinalizeDocumentCommandHandler>(
                new FinalizeDocumentCommand(documentId, auditContext), null, ct),
            DocumentAuditOperation.Void => await RunDocumentDecision<VoidDocumentCommand, VoidDocumentCommandHandler>(
                new VoidDocumentCommand(documentId, voidReason, auditContext), null, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    /// <summary>Runs a field update through the transaction and rejection audit.</summary>
    public async ValueTask<Result> UpdateField(UpdateDocumentFieldCommand command, CancellationToken ct) =>
        await RunDocumentDecision<UpdateDocumentFieldCommand, UpdateDocumentFieldCommandHandler>(command, null, ct);

    /// <summary>Seeds a confirmed booking with its customer and tour.</summary>
    public async ValueTask<Guid> SeedConfirmedBooking(DateTime createdAt, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
        var customer = EntityBuilders.BuildCustomer(options: null);
        var tour = EntityBuilders.BuildTour();
        var booking = tour.AddBooking(
            TourBookingRequest.CreateSingle(customer.Id, BikeType.Regular, RoomType.DoubleOccupancy, BookingDiscountDefinition.None),
            createdAt).Value;
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        dbContext.Customers.Add(customer);
        dbContext.Tours.Add(tour);
        _ = await dbContext.SaveChangesAsync(ct);
        return booking.Id;
    }

    /// <summary>Seeds a confirmed double booking with both referenced customers.</summary>
    public async ValueTask<(Guid BookingId, Guid PrincipalCustomerId, Guid CompanionCustomerId)> SeedConfirmedDoubleBooking(
        DateTime createdAt, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
        var principal = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "document-principal@example.test"));
        var companion = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "document-companion@example.test"));
        var tour = EntityBuilders.BuildTour();
        var booking = tour.AddBooking(
            TourBookingRequest.CreateDouble(principal.Id, BikeType.Regular, companion.Id, BikeType.Regular, RoomType.DoubleOccupancy),
            createdAt).Value;
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        dbContext.Customers.AddRange(principal, companion);
        dbContext.Tours.Add(tour);
        _ = await dbContext.SaveChangesAsync(ct);
        return (booking.Id, principal.Id, companion.Id);
    }

    /// <summary>Removes a synthetic customer from the fixture database while retaining its booking reference.</summary>
    public async Task DeleteCustomerRow(Guid customerId, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        var deleted = await dbContext.Database.ExecuteSqlAsync(
            $"""DELETE FROM "Customers" WHERE "Id" = {customerId};""", ct);
        deleted.ShouldBe(1);
    }

    /// <summary>Seeds a reviewed draft using the current version computed from its PostgreSQL booking and tour.</summary>
    public async ValueTask<DocumentDraft> SeedReviewedDraft(DateTime createdAt, CancellationToken ct)
    {
        var bookingId = await SeedConfirmedBooking(createdAt, ct);
        await using var dbContext = CreateDbContext();
        using var host = CreateDocumentCommandHost();
        await using var scope = host.Services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IDocumentSourceVersionReader>();
        var source = await reader.Read(bookingId, ct);
        var document = DocumentDraftInfrastructureTestData.CreateDraft(createdAt, bookingId, source.Result.Value);
        document.BeginReview(createdAt).IsSuccess.ShouldBeTrue();
        dbContext.DocumentLineages.AddRange(CreateLineages([document]));
        _ = await dbContext.SaveChangesAsync(ct);
        return document;
    }

    /// <summary>Runs document generation through the Admin transaction and rollback hook.</summary>
    public async ValueTask<Result<Guid>> GenerateDocument(
        DocumentAuditOperation operation,
        Guid resourceId,
        DocumentAuditContext auditContext,
        IdempotencyKey key,
        CancellationToken ct) => operation switch
        {
            DocumentAuditOperation.Generate =>
                await RunDocumentCommand<GenerateContractDraftCommand, GenerateContractDraftCommandHandler, Result<Guid>>(
                    new GenerateContractDraftCommand(resourceId, auditContext, key), null, ct),
            DocumentAuditOperation.Regenerate =>
                await RunDocumentCommand<RegenerateDocumentDraftCommand, RegenerateDocumentDraftCommandHandler, Result<Guid>>(
                    new RegenerateDocumentDraftCommand(resourceId, auditContext, key), null, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    /// <summary>Seeds a ready branding projection for generation against this scenario database.</summary>
    public async Task SeedDocumentBranding(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        var store = new EfBrandingProjectionStore(dbContext);
        store.Replace(new BrandingProjectionState(
            Guid.CreateVersion7(), 1, "Viajantes", "#102030", "#405060", "#fdfdfd", "#111111", "Montserrat", "Inter", null));
        await store.Save(ct);
    }

    private IHost CreateDocumentCommandHost(Action<IServiceCollection>? configure = null, bool addRuntimeBackgroundServices = false) =>
        CreateDocumentCommandHost(connectionString, configure, addRuntimeBackgroundServices);

    private static IHost CreateDocumentCommandHost(
        string databaseConnectionString, Action<IServiceCollection>? configure, bool addRuntimeBackgroundServices)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration[$"ConnectionStrings:{ResourceNames.AdminDatabase}"] = databaseConnectionString;
        builder.Services.AddSingleton(TimeProvider.System);
        builder.AddInfrastructure(addRuntimeBackgroundServices).AddApplication();
        configure?.Invoke(builder.Services);
        return builder.Build();
    }

    /// <summary>Migrates the database and stores the audit records.</summary>
    public async ValueTask SeedAudits(params DocumentAuditRecord[] records)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(TestContext.Current.CancellationToken);
        var store = new DocumentAuditStore(dbContext);
        foreach (var record in records)
        {
            store.Add(record);
        }

        await dbContext.SaveEntities(TestContext.Current.CancellationToken);
    }

    /// <summary>Migrates the database and stores one audit record.</summary>
    public async ValueTask SeedAudit(DocumentAuditRecord record) => await SeedAudits(record);

    /// <summary>Purges drafts expired at the given time and returns how many were removed.</summary>
    public async ValueTask<int> PurgeExpiredDrafts(DateTime now, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return (await new DocumentStore(dbContext).PurgeExpiredDrafts(now, NoHeldLineages.Filter, ct)).Purged;
    }

    /// <summary>Purges expired drafts using a context with retry on failure enabled and returns how many were removed.</summary>
    public async ValueTask<int> PurgeExpiredDraftsWithRetries(DateTime now, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext(enableRetryOnFailure: true);
        return (await new DocumentStore(dbContext).PurgeExpiredDrafts(now, NoHeldLineages.Filter, ct)).Purged;
    }

    /// <summary>Installs a trigger that fails every document lineage delete.</summary>
    public async Task InstallLineageDeleteFailure(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        _ = await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE FUNCTION "FailDocumentLineageDelete"()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
                RAISE EXCEPTION 'Injected lineage cleanup failure.';
            END;
            $$;

            CREATE TRIGGER "TR_DocumentLineages_FailDelete"
            BEFORE DELETE ON "DocumentLineages"
            FOR EACH ROW EXECUTE FUNCTION "FailDocumentLineageDelete"();
            """,
            ct);
    }

    /// <summary>Installs a trigger that rejects audit inserts in the scenario database.</summary>
    public async Task InstallAuditInsertFailure(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        _ = await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE FUNCTION "FailDocumentAuditInsert"()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
                RAISE EXCEPTION 'Injected audit write failure.';
            END;
            $$;

            CREATE TRIGGER "TR_DocumentAuditRecords_FailInsert"
            BEFORE INSERT ON "DocumentAuditRecords"
            FOR EACH ROW EXECUTE FUNCTION "FailDocumentAuditInsert"();
            """,
            ct);
    }

    /// <summary>Restores normal audit writes after the scenario injected an insert failure.</summary>
    public async Task RestoreAuditInserts(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        _ = await dbContext.Database.ExecuteSqlRawAsync(
            """
            DROP TRIGGER "TR_DocumentAuditRecords_FailInsert" ON "DocumentAuditRecords";
            DROP FUNCTION "FailDocumentAuditInsert"();
            """,
            ct);
    }

    /// <summary>Returns whether a purge invalidated a stale loaded lineage so that saving an update to it fails with a concurrency conflict.</summary>
    public async ValueTask<bool> HasPurgeInvalidatedStaleLineage(
        Guid documentId,
        DateTime now,
        CancellationToken ct)
    {
        await using var staleContext = CreateDbContext();
        var staleLineage = await new DocumentStore(staleContext).GetByDocumentId(documentId, ct);

        await using (var purgeContext = CreateDbContext())
        {
            _ = await new DocumentStore(purgeContext).PurgeExpiredDrafts(now, NoHeldLineages.Filter, ct);
        }

        staleLineage.ShouldNotBeNull().UpdateField(
                documentId,
                "greeting",
                "Stale update",
                now.AddMinutes(1),
                DocumentDraftInfrastructureTestData.CreateAuditContext())
            .IsSuccess.ShouldBeTrue();

        try
        {
            _ = await staleContext.SaveChangesAsync(ct);
            return false;
        }
        catch (DbUpdateConcurrencyException)
        {
            return true;
        }
    }

    /// <summary>Loads all drafts with their fields ordered by creation time.</summary>
    public async ValueTask<DocumentDraft[]> GetDocuments(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.DocumentDrafts
            .Include(document => document.Fields)
            .OrderBy(document => document.CreatedAt)
            .ToArrayAsync(ct);
    }

    /// <summary>Counts the stored document lineages.</summary>
    public async ValueTask<int> GetLineageCount(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.DocumentLineages.CountAsync(ct);
    }

    /// <summary>Loads one revision and its sealed artifact for persistence assertions.</summary>
    public async ValueTask<DocumentDraft?> GetDocumentById(Guid id, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        var lineage = await new DocumentStore(dbContext).GetByDocumentId(id, ct);
        var revision = lineage?.GetRevision(id);
        if (revision is not null)
        {
            await dbContext.Entry(revision).Reference(DocumentDraftConfiguration.FinalizedArtifactNavigation).LoadAsync(ct);
        }

        return revision;
    }

    /// <summary>Loads the lineage that contains the given document id.</summary>
    public async ValueTask<DocumentLineage?> GetLineageByDocumentId(Guid id, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await new DocumentStore(dbContext).GetByDocumentId(id, ct);
    }

    /// <summary>Reads the bytes for one currently finalized revision.</summary>
    public async ValueTask<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid id, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await new DocumentStore(dbContext).ReadFinalizedArtifactContent(id, ct);
    }

    /// <summary>Runs the artifact report from its real local operator entry point.</summary>
    public static async Task<TestProcessResult> RunArtifactReport(string? reportConnection, CancellationToken ct, params string[] reportArguments)
    {
        string[] arguments =
        [
            Path.Combine(AppContext.BaseDirectory, "ViajantesTurismo.MigrationService.dll"),
            "report",
            "finalized-artifacts",
            .. reportArguments
        ];
        var environment = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
            .Select(entry => (string)entry.Key)
            .Where(key => key.StartsWith("ConnectionStrings__", StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("ConnectionStrings:", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(key => key, _ => (string?)null, StringComparer.Ordinal);
        environment["DOTNET_ENVIRONMENT"] = "Production";
        environment["VT_DOCUMENT_ARTIFACT_REPORT_CONNECTION"] = reportConnection;
        return await TestProcess.Run("dotnet", AppContext.BaseDirectory, arguments, ct, environment);
    }

    /// <summary>Migrates this scenario's isolated database to the named migration, or to the latest when null.</summary>
    public async ValueTask MigrateTo(string? migration, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.GetService<IMigrator>().MigrateAsync(migration, ct);
    }

    /// <summary>Reads the audit metadata projection for a document id.</summary>
    public async ValueTask<DocumentAuditMetadata?> GetAuditMetadataById(Guid id, CancellationToken ct) =>
        await WithDocumentReadServices((documents, _) => documents.GetAuditMetadataById(id, ct));

    /// <summary>Reads the document query projection for a document id.</summary>
    public async ValueTask<GetDocumentDto?> GetDocumentProjectionById(Guid id, CancellationToken ct) =>
        await WithDocumentReadServices((documents, _) => documents.GetById(id, ct));

    /// <summary>Reads the current source version from the seeded booking and tour.</summary>
    public async ValueTask<DocumentSourceVersionRead> GetDocumentSourceVersion(Guid bookingId, CancellationToken ct) =>
        await WithDocumentReadServices((_, sources) => sources.Read(bookingId, ct));

    private async ValueTask<T> WithDocumentReadServices<T>(
        Func<DocumentQueryService, IDocumentSourceVersionReader, Task<T>> action)
    {
        await using var readContext = CreateReadDbContext();
        await using var writeContext = CreateDbContext();
        using var protection = new PaymentProtection(new ConfigurationBuilder().Build());
        var queries = new QueryService(readContext, new PaymentHistoryStore(writeContext, protection));
        var sources = new DocumentSourceVersionReader(queries);
        return await action(new DocumentQueryService(readContext, sources), sources);
    }

    /// <summary>Returns whether a lineage update loaded concurrently by two contexts fails with a concurrency conflict.</summary>
    public async ValueTask<bool> HasConcurrentLineageUpdateConflict(Guid documentId, DateTime now, CancellationToken ct)
    {
        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();
        var firstLineage = await new DocumentStore(firstContext).GetByDocumentId(documentId, ct);
        var secondLineage = await new DocumentStore(secondContext).GetByDocumentId(documentId, ct);
        var auditContext = DocumentAuditContext.Create(
            "9c5ff2e6-8b35-4f78-9df3-ef15af8e92a4",
            "9a3ca841b4354928861c660a6e4e1b99").Value;

        firstLineage.ShouldNotBeNull().UpdateField(
                documentId,
                "greeting",
                "First update",
                now.AddMinutes(1),
                auditContext)
            .IsSuccess.ShouldBeTrue();
        secondLineage.ShouldNotBeNull().UpdateField(
                documentId,
                "greeting",
                "Second update",
                now.AddMinutes(2),
                auditContext)
            .IsSuccess.ShouldBeTrue();
        _ = await firstContext.SaveChangesAsync(ct);

        try
        {
            _ = await secondContext.SaveChangesAsync(ct);
            return false;
        }
        catch (DbUpdateConcurrencyException)
        {
            return true;
        }
    }

    /// <summary>Races the initial saves of two drafts and returns the conflict each save captured, or <see langword="null" /> when it succeeded.</summary>
    public async Task<Exception?[]> SaveInitialRevisionsConcurrently(
        DocumentDraft first,
        DocumentDraft second,
        CancellationToken ct)
    {
        await using (var setupContext = CreateDbContext())
        {
            await setupContext.Database.MigrateAsync(ct);
            await SeedBookings(
                setupContext,
                [first.BookingId!.Value, second.BookingId!.Value],
                BookingStatus.Confirmed,
                ct);
        }

        var barrier = new DocumentSaveBarrierInterceptor();
        var firstSave = CaptureConcurrentInitialSave(first, barrier, ct);
        var secondSave = CaptureConcurrentInitialSave(second, barrier, ct);
        try
        {
            await barrier.BothSaving.WaitAsync(TimeSpan.FromSeconds(10), ct);
        }
        finally
        {
            barrier.Release();
        }

        return await Task.WhenAll(firstSave, secondSave);
    }

    /// <summary>Races two replacement revisions of one document and returns the conflict each save captured, or <see langword="null" /> when it succeeded.</summary>
    public async Task<Exception?[]> SaveReplacementRevisionsConcurrently(
        Guid documentId,
        DateTime createdAt,
        CancellationToken ct)
    {
        var barrier = new DocumentSaveBarrierInterceptor();
        var firstSave = CaptureConcurrentReplacementSave(documentId, createdAt, barrier, ct);
        var secondSave = CaptureConcurrentReplacementSave(documentId, createdAt, barrier, ct);
        try
        {
            await barrier.BothSaving.WaitAsync(TimeSpan.FromSeconds(10), ct);
        }
        finally
        {
            barrier.Release();
        }

        return await Task.WhenAll(firstSave, secondSave);
    }

    /// <summary>Races two mutations of one lineage and returns the conflict each save captured, or <see langword="null" /> when it succeeded.</summary>
    public async Task<Exception?[]> SaveLineageMutationsConcurrently(
        Guid documentId,
        Func<DocumentLineage, Result> firstMutation,
        Func<DocumentLineage, Result> secondMutation,
        CancellationToken ct)
    {
        var barrier = new DocumentSaveBarrierInterceptor();
        var firstSave = CaptureConcurrentLineageMutation(documentId, firstMutation, barrier, ct);
        var secondSave = CaptureConcurrentLineageMutation(documentId, secondMutation, barrier, ct);
        try
        {
            await barrier.BothSaving.WaitAsync(TimeSpan.FromSeconds(10), ct);
        }
        finally
        {
            barrier.Release();
        }

        return await Task.WhenAll(firstSave, secondSave);
    }

    /// <summary>
    /// Saves two mutations of one lineage loaded at the same version, overlapping their transactions in a fixed order:
    /// the first save executes and holds its commit, the second save starts and blocks on the first save's row locks,
    /// then the first commits. Returns the conflict each save captured, or <see langword="null" /> when it succeeded.
    /// </summary>
    public async Task<Exception?[]> SaveOverlappingLineageMutations(
        Guid documentId,
        Func<DocumentLineage, Result> committingMutation,
        Func<DocumentLineage, Result> blockedMutation,
        CancellationToken ct)
    {
        var commitGate = new DocumentCommitGateInterceptor();
        await using var committingContext = CreateDbContext(interceptor: commitGate);
        await using var blockedContext = CreateDbContext();
        await LoadAndMutateLineage(committingContext, documentId, committingMutation, ct);
        await LoadAndMutateLineage(blockedContext, documentId, blockedMutation, ct);

        var committingSave = CaptureExpectedConflict(() => committingContext.SaveEntities(ct));
        Task<Exception?> blockedSave;
        try
        {
            await commitGate.ReadyToCommit.WaitAsync(TimeSpan.FromSeconds(10), ct);
            blockedSave = CaptureExpectedConflict(() => blockedContext.SaveEntities(ct));
            await WaitForBlockedSession(ct);
        }
        finally
        {
            commitGate.Release();
        }

        return [await committingSave, await blockedSave];
    }

    /// <summary>Races two generation attempts on the same idempotency key and returns both outcomes plus the replayed result.</summary>
    public async Task<(Result<Guid>[] Attempts, Result<Guid> Replay)> GenerateWithSameKeyConcurrently(
        DocumentDraft first,
        DocumentDraft second,
        IdempotencyKey key,
        string requestFingerprint,
        CancellationToken ct)
    {
        await using (var setupContext = CreateDbContext())
        {
            await setupContext.Database.MigrateAsync(ct);
            await SeedBookings(
                setupContext,
                [first.BookingId!.Value, second.BookingId!.Value],
                BookingStatus.Confirmed,
                ct);
        }

        var barrier = new DocumentSaveBarrierInterceptor();
        var services = new ServiceCollection();
        services.AddSingleton(barrier);
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIdempotencyStore<AdminWriteDbContext>();
        services.AddAdminDispositionHolds();
        services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        services.AddPostgreSqlIntegrationEventTransportProducer<AdminWriteDbContext>(IntegrationEventConsumerNames.Catalog);
        services.AddDbContext<AdminWriteDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(connectionString);
            options.AddInterceptors(serviceProvider.GetRequiredService<DocumentSaveBarrierInterceptor>());
        });
        await using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
        var scope = IdempotencyScope.From($"admin.documents.generate-contract-draft:{first.BookingId:N}");
        var storedKey = DocumentCommandIdempotency.DigestKey(key);
        var competingAttemptCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var firstOperationScope = serviceProvider.CreateAsyncScope();
        await using var secondOperationScope = serviceProvider.CreateAsyncScope();
        var firstAttempt = CaptureSameKeyGeneration(
            first,
            scope,
            storedKey,
            requestFingerprint,
            competingAttemptCompleted,
            firstOperationScope.ServiceProvider,
            ct);
        var secondAttempt = CaptureSameKeyGeneration(
            second,
            scope,
            storedKey,
            requestFingerprint,
            competingAttemptCompleted,
            secondOperationScope.ServiceProvider,
            ct);
        try
        {
            await barrier.BothSaving.WaitAsync(TimeSpan.FromSeconds(10), ct);
        }
        finally
        {
            barrier.Release();
        }

        var attempts = await Task.WhenAll(firstAttempt, secondAttempt);
        await using var replayScope = serviceProvider.CreateAsyncScope();
        var replayStore = replayScope.ServiceProvider.GetRequiredService<IIdempotencyStore>();
        var replayContext = replayScope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var replayCoordinator = new DocumentCommandIdempotency(replayStore, replayContext, TimeProvider.System);
        var replay = await replayCoordinator.GetExistingResult(scope, storedKey, requestFingerprint, ct)
            ?? throw new InvalidOperationException("The completed document idempotency key did not produce a replay.");
        return (attempts, replay);
    }

    /// <summary>Reads the audit records of a booking ordered by occurrence time.</summary>
    public async Task<DocumentAuditRecord[]> GetDocumentAuditsForBooking(Guid bookingId, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.DocumentAuditRecords
            .Where(record => record.BookingId == bookingId)
            .OrderBy(record => record.OccurredAtUtc)
            .ToArrayAsync(ct);
    }

    /// <summary>Reads the audit records that name a document ordered by occurrence time.</summary>
    public async Task<DocumentAuditRecord[]> GetDocumentAuditsForDocument(Guid documentId, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.DocumentAuditRecords
            .Where(record => record.DocumentId == documentId)
            .OrderBy(record => record.Id)
            .ToArrayAsync(ct);
    }

    /// <summary>Reads the audit records for a request, including records that do not name a document.</summary>
    public async Task<DocumentAuditRecord[]> GetDocumentAuditsForCorrelation(string correlationId, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.DocumentAuditRecords
            .Where(record => record.CorrelationId == correlationId)
            .ToArrayAsync(ct);
    }

    /// <summary>Reads the stored idempotency state for the document generation scope of a booking and key, or <see langword="null" /> when absent.</summary>
    public async Task<string?> GetIdempotencyState(
        Guid bookingId,
        IdempotencyKey key,
        CancellationToken ct) =>
        await GetIdempotencyState(IdempotencyScope.From($"admin.documents.generate-contract-draft:{bookingId:N}"), key, ct);

    /// <summary>Reads the stored idempotency state for the supplied operation scope and key.</summary>
    public async Task<string?> GetIdempotencyState(
        IdempotencyScope scope,
        IdempotencyKey key,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.Database.SqlQueryRaw<string>(
                """
                SELECT "State" AS "Value"
                FROM "messaging"."idempotency_keys"
                WHERE "Scope" = {0}
                  AND "Key" = {1}
                """,
                scope.Value,
                DocumentCommandIdempotency.DigestKey(key).Value)
            .SingleOrDefaultAsync(ct);
    }

    /// <summary>Saves two drafts as lineages to provoke a duplicate revision violation.</summary>
    public async Task SaveDuplicateRevisions(
        DocumentDraft first,
        DocumentDraft second,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
        await SeedBookings(dbContext, [first.BookingId!.Value, second.BookingId!.Value], BookingStatus.Confirmed, ct);
        dbContext.DocumentLineages.AddRange(CreateLineages([first, second]));
        await dbContext.SaveEntities(ct);
    }

    /// <summary>Saves a draft forced into an existing lineage to provoke a duplicate revision violation.</summary>
    public async Task SaveDuplicateRevision(
        Guid documentLineageId,
        DocumentDraft duplicate,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await SeedBookings(dbContext, [duplicate.BookingId!.Value], BookingStatus.Confirmed, ct);
        dbContext.DocumentDrafts.Add(duplicate);
        dbContext.Entry(duplicate)
            .Property(document => document.DocumentLineageId)
            .CurrentValue = documentLineageId;

        await dbContext.SaveEntities(ct);
    }

    /// <summary>Saves two drafts whose booking id is made identical to provoke a duplicate booking-and-type violation.</summary>
    public async Task SaveDuplicateBookingTypeRevision(
        DocumentDraft first,
        DocumentDraft second,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
        await SeedBookings(dbContext, [first.BookingId!.Value, second.BookingId!.Value], BookingStatus.Confirmed, ct);
        var lineages = CreateLineages([first, second]);
        dbContext.DocumentLineages.AddRange(lineages);
        dbContext.Entry(second)
            .Property(document => document.BookingId)
            .CurrentValue = first.BookingId;

        await dbContext.SaveEntities(ct);
    }

    /// <summary>Saves two tours that share one identifier to provoke a uniqueness violation.</summary>
    public async Task SaveDuplicateTourIdentifier(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
        var identifier = $"duplicate-document-test-{Guid.CreateVersion7():N}";
        dbContext.Tours.AddRange(
            EntityBuilders.BuildTour(new TourOptions(Identifier: identifier, Name: $"First {identifier}")),
            EntityBuilders.BuildTour(new TourOptions(Identifier: identifier, Name: $"Second {identifier}")));

        await dbContext.SaveEntities(ct);
    }

    /// <summary>Saves a document for a booking seeded with the given status, or with no booking when the status is <see langword="null" />.</summary>
    public async Task SaveDocumentForBookingStatus(
        DocumentDraft document,
        BookingStatus? bookingStatus,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
        if (bookingStatus is not null)
        {
            await SeedBookings(dbContext, [document.BookingId!.Value], bookingStatus.Value, ct);
        }

        dbContext.DocumentLineages.Add(DocumentLineage.Restore([document]));
        await dbContext.SaveEntities(ct);
    }

    /// <summary>Reads one document audit record by id, or <see langword="null" /> when absent.</summary>
    public async ValueTask<DocumentAuditRecord?> GetAuditRecord(Guid id, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.DocumentAuditRecords.SingleOrDefaultAsync(record => record.Id == id, ct);
    }

    /// <summary>Returns the column names of the document audit table in alphabetical order.</summary>
    public async ValueTask<string[]> GetDocumentAuditColumnNames(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
        return await dbContext.Database.SqlQueryRaw<string>(
                """
                SELECT column_name AS "Value"
                FROM information_schema.columns
                WHERE table_schema = 'public'
                  AND table_name = 'DocumentAuditRecords'
                ORDER BY column_name
                """)
            .ToArrayAsync(ct);
    }

    /// <summary>Purges expired document audit records and returns how many were removed.</summary>
    public async ValueTask<int> PurgeExpiredAuditRecords(DateTime now, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        var removedCount = (await new DocumentAuditStore(dbContext).PurgeExpiredRecords(now, NoHeldLineages.Filter, ct)).Purged;
        _ = await dbContext.SaveChangesAsync(ct);
        return removedCount;
    }

    /// <summary>Runs the audit purge handler at the given time, recording evidence, and returns how many records were removed.</summary>
    public async ValueTask<int> PurgeExpiredAuditRecordsWithEvidence(DateTime now, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        var handler = CreateAuditPurgeHandler(dbContext, dbContext, now);
        var auditContext = DocumentAuditContext.Create("system:test-purge", Guid.CreateVersion7().ToString("N")).Value;
        return (await handler.Handle(new PurgeExpiredDocumentAuditsCommand(auditContext), ct)).Purged;
    }

    /// <summary>Runs the audit purge handler with a first commit that fails and returns the failure it rethrew.</summary>
    public async ValueTask<InvalidOperationException> PurgeExpiredAuditRecordsWhenTheFirstCommitFails(
        DateTime now,
        InvalidOperationException commitFailure,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        var handler = CreateAuditPurgeHandler(dbContext, new FailingFirstSaveUnitOfWork(commitFailure, dbContext), now);
        var auditContext = DocumentAuditContext.Create("system:test-purge", Guid.CreateVersion7().ToString("N")).Value;
        Func<Task> purge = async () => await handler.Handle(new PurgeExpiredDocumentAuditsCommand(auditContext), ct);
        return await purge.ShouldThrow<InvalidOperationException>();
    }

    /// <summary>Reads the stored purge evidence ordered by time.</summary>
    public async ValueTask<DocumentAuditPurgeRecord[]> GetPurgeEvidence(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.DocumentAuditPurgeRecords.AsNoTracking().OrderBy(record => record.OccurredAtUtc).ToArrayAsync(ct);
    }

    /// <summary>Reads the stored draft and idempotency purge evidence ordered by time.</summary>
    public async ValueTask<DocumentRetentionPurgeRecord[]> GetRetentionPurgeEvidence(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.DocumentRetentionPurgeRecords.AsNoTracking().OrderBy(record => record.OccurredAtUtc).ToArrayAsync(ct);
    }

    /// <summary>Records synthetic completed runs independently of the hosted workers.</summary>
    public async Task SeedMaintenanceEvidence(
        IReadOnlyList<DocumentRetentionPurgeRecord> retentionRuns,
        DocumentAuditPurgeRecord auditRun,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        dbContext.DocumentRetentionPurgeRecords.AddRange(retentionRuns);
        dbContext.DocumentAuditPurgeRecords.Add(auditRun);
        _ = await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>Runs one batch for each registered document retention worker through the production sender.</summary>
    public async Task RunRegisteredMaintenanceBatches(DateTimeOffset now, CancellationToken ct)
    {
        using var host = CreateDocumentCommandHost(services =>
        {
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(now));
            services.AddMediator();
        }, addRuntimeBackgroundServices: true);
        await using var scope = host.Services.CreateAsyncScope();
        var drain = scope.ServiceProvider.GetRequiredService<DocumentMaintenanceDrain>();
        foreach (var job in DocumentMaintenanceSchedule.Jobs)
        {
            _ = await drain.RunBatch(job, ct);
        }
    }

    /// <summary>Runs one batch of a single job through the registered document maintenance drain.</summary>
    public async Task<int> RunMaintenanceBatch(DocumentMaintenanceJob job, DateTimeOffset now, CancellationToken ct)
    {
        using var host = CreateDocumentCommandHost(services =>
        {
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(now));
            services.AddMediator();
        }, addRuntimeBackgroundServices: true);
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DocumentMaintenanceDrain>().RunBatch(job, ct);
    }

    /// <summary>Starts the registered workers, then reads their committed history from an independent host.</summary>
    public async Task<(DocumentMaintenanceHistoryDto History, GetDocumentMaintenanceTimelineDto DraftTimeline)> ReadMaintenanceAfterWorkerStartup(
        DateTimeOffset now, CancellationToken ct)
    {
        await RunMaintenanceStartup(now,
            static recorded => recorded.DraftRuns.Count >= 2 && recorded.AuditRuns.Count >= 1 && recorded.IdempotencyRuns.Count >= 1,
            ct);

        using var reader = CreateDocumentCommandHost(services => services.AddMediator(), addRuntimeBackgroundServices: false);
        try
        {
            await reader.StartAsync(ct);
            await using var scope = reader.Services.CreateAsyncScope();
            var history = scope.ServiceProvider.GetRequiredService<IDocumentMaintenanceHistoryQuery>();
            var timeline = scope.ServiceProvider.GetRequiredService<IDocumentMaintenanceTimelineQuery>();
            return (await history.Read(ct), await timeline.Read(
                DocumentMaintenanceJob.Drafts, ContractConstants.DefaultDocumentMaintenancePageSize, null, ct));
        }
        finally
        {
            await reader.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>Rejects or allows draft purge evidence inserts on this disposable database.</summary>
    public async Task SetDraftEvidenceRejected(bool reject, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        var statement = reject
            ? """
                ALTER TABLE "DocumentRetentionPurgeRecords" ADD CONSTRAINT "RejectDraftMaintenanceEvidence"
                    CHECK ("Kind" <> 'Drafts') NOT VALID
                """
            : """ALTER TABLE "DocumentRetentionPurgeRecords" DROP CONSTRAINT "RejectDraftMaintenanceEvidence" """;
        _ = await dbContext.Database.ExecuteSqlRawAsync(statement, ct);
    }

    /// <summary>Observes the real Scheduler's draft failure and the committed sibling history.</summary>
    public async Task<(DocumentMaintenanceHistoryDto History, RecordedLog Failure)> ReadMaintenanceAfterDraftStartupFailure(
        DateTimeOffset now, CancellationToken ct)
    {
        using var logger = new RecordingLoggerProvider();
        await RunMaintenanceStartup(now, recorded => recorded.AuditRuns.Count >= 1 && recorded.IdempotencyRuns.Count >= 1
            && logger.Records.Any(IsDraftSchedulerFailure), ct, logger, PostgreSqlScheduleRunStatus.Failed);
        return (await ReadMaintenanceHistory(ct), logger.Records.Single(IsDraftSchedulerFailure));
    }

    private static bool IsDraftSchedulerFailure(RecordedLog record) =>
        record.Level == LogLevel.Error
        && record.EventId is { Id: 3012, Name: "MaintenanceSchedulerDrainFailed" }
        && record.State.Any(tag => tag.Key == "JobName" && tag.Value is "admin-document-draft-retention");

    private async Task RunMaintenanceStartup(
        DateTimeOffset now, Func<DocumentMaintenanceHistoryDto, bool> completed, CancellationToken ct, ILoggerProvider? logger = null,
        PostgreSqlScheduleRunStatus draftOutcome = PostgreSqlScheduleRunStatus.Succeeded)
    {
        using var workerHost = CreateDocumentCommandHost(services =>
        {
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(now));
            services.AddMediator();
            if (logger is not null)
            {
                services.AddLogging(logging => logging.AddProvider(logger));
            }
        }, addRuntimeBackgroundServices: true);
        using var startup = CancellationTokenSource.CreateLinkedTokenSource(ct);
        startup.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            await workerHost.StartAsync(startup.Token);
            await using var scope = workerHost.Services.CreateAsyncScope();
            var history = scope.ServiceProvider.GetRequiredService<IDocumentMaintenanceHistoryQuery>();
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(20));
            do
            {
                var recorded = await history.Read(startup.Token);
                if (completed(recorded))
                {
                    var scheduler = scope.ServiceProvider.GetRequiredService<PostgreSqlJobScheduler>();
                    foreach (var job in DocumentMaintenanceSchedule.Jobs)
                    {
                        var outcome = job == DocumentMaintenanceJob.Drafts ? draftOutcome : PostgreSqlScheduleRunStatus.Succeeded;
                        _ = await WaitForMaintenanceRun(scheduler, job, outcome, startup.Token);
                    }

                    return;
                }
            }
            while (await timer.WaitForNextTickAsync(startup.Token));
        }
        finally
        {
            await workerHost.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>Reads the registered maintenance-history query in a fresh host against the existing database.</summary>
    public async Task<DocumentMaintenanceHistoryDto> ReadMaintenanceHistory(CancellationToken ct)
    {
        using var host = CreateDocumentCommandHost(services => services.AddMediator(), addRuntimeBackgroundServices: false);
        await using var scope = host.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IDocumentMaintenanceHistoryQuery>();
        return await query.Read(ct);
    }

    /// <summary>Queues the persisted failed draft execution for retry through the audited application command.</summary>
    internal async Task RetryFailedDraftMaintenance(CancellationToken ct)
    {
        await using var dataSource = CreateMaintenanceDataSource();
        var scheduler = new PostgreSqlJobScheduler(dataSource, DocumentMaintenanceSchedule.DurableSchema);
        var failed = await WaitForMaintenanceRun(scheduler, DocumentMaintenanceJob.Drafts, PostgreSqlScheduleRunStatus.Failed, ct);
        var retry = new ControlDocumentMaintenanceCommand(
            DocumentMaintenanceJob.Drafts,
            DocumentMaintenanceControlAction.Retry,
            new CreateDocumentMaintenanceControlDto
            {
                RequestId = Guid.CreateVersion7(),
                Confirmed = true,
                Reason = "Synthetic maintenance recovery.",
                FailedRunId = failed.RunId,
            },
            "synthetic-maintenance-operator");
        var result = await ControlMaintenance(retry, ct);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException("The app did not accept the draft maintenance retry.");
        }
    }

    /// <summary>Registers a test schedule far enough in the future to isolate an operator control.</summary>
    public async Task RegisterMaintenanceSchedule(DocumentMaintenanceJob job, CancellationToken ct)
    {
        using var host = CreateDocumentCommandHost();
        var scheduler = host.Services.GetRequiredService<PostgreSqlJobScheduler>();
        await scheduler.Register(DocumentMaintenanceSchedule.GetJobName(job), TimeProvider.System.GetUtcNow().AddDays(4),
            DocumentMaintenanceSchedule.FixedDelay, ct);
    }

    /// <summary>Creates the actual scheduler host with time to exercise a held-draft heartbeat.</summary>
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned test host owns and disposes the underlying IHost.")]
    internal DurableDocumentMaintenanceTestHost CreateDurableMaintenanceHost()
    {
        var settings = new NpgsqlConnectionStringBuilder(connectionString) { CommandTimeout = 90 };
        return new DurableDocumentMaintenanceTestHost(CreateDocumentCommandHost(
            settings.ConnectionString, services => services.AddMediator(), addRuntimeBackgroundServices: true));
    }

    /// <summary>Creates a separately owned connection pool to inspect runtime work.</summary>
    internal NpgsqlDataSource CreateMaintenanceDataSource() => NpgsqlDataSource.Create(connectionString);

    /// <summary>Waits for one execution state using a separate scheduler reader.</summary>
    internal static async Task<PostgreSqlScheduleRun> WaitForMaintenanceRun(
        PostgreSqlJobScheduler scheduler, DocumentMaintenanceJob job, PostgreSqlScheduleRunStatus status, CancellationToken ct) =>
        await WaitForMaintenanceRun(scheduler, DocumentMaintenanceSchedule.GetJobName(job), status, ct);

    /// <summary>Waits for a named job to reach the requested execution state.</summary>
    internal static async Task<PostgreSqlScheduleRun> WaitForMaintenanceRun(
        PostgreSqlJobScheduler scheduler, string jobName, PostgreSqlScheduleRunStatus status, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(35));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
        do
        {
            var page = await scheduler.ReadHistory(jobName, null, 1, timeout.Token);
            if (page.Runs is [{ Status: var current } run] && current == status)
            {
                return run;
            }
        }
        while (await timer.WaitForNextTickAsync(timeout.Token));

        throw new InvalidOperationException("The expected maintenance state was not observed.");
    }

    /// <summary>Moves an owned test execution beyond its database-clock lease expiry.</summary>
    internal static async Task<int> ExpireMaintenanceLease(NpgsqlDataSource dataSource, Guid runId, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand("""
            UPDATE document_maintenance.scheduler_executions
            SET observed_until = pg_catalog.statement_timestamp() - interval '1 second'
            WHERE run_id = $1
            """);
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = runId });
        return await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Reads the database-clock expiry of the test execution.</summary>
    internal static async Task<DateTimeOffset> ReadMaintenanceLeaseDeadline(
        NpgsqlDataSource dataSource, Guid runId, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand(
            "SELECT observed_until FROM document_maintenance.scheduler_executions WHERE run_id = $1");
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = runId });
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            throw new InvalidOperationException("The maintenance test execution is absent.");
        }

        return await reader.GetFieldValueAsync<DateTimeOffset>(0, ct);
    }

    /// <summary>Waits for the real durable worker to extend its database-clock lease.</summary>
    internal static async Task<DateTimeOffset> WaitForMaintenanceLeaseRenewal(
        NpgsqlDataSource dataSource, Guid runId, DateTimeOffset initialDeadline, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(40));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        do
        {
            var deadline = await ReadMaintenanceLeaseDeadline(dataSource, runId, timeout.Token);
            if (deadline > initialDeadline)
            {
                return deadline;
            }
        }
        while (await timer.WaitForNextTickAsync(timeout.Token));

        throw new InvalidOperationException("The durable maintenance lease was not renewed.");
    }

    /// <summary>
    /// Applies a control straight to the store, either inside a transaction that is rolled back afterwards or outside the
    /// command transaction the production pipeline opens.
    /// </summary>
    public async Task<Result> ApplyMaintenanceControlToStore(
        ControlDocumentMaintenanceCommand command, bool withinTransaction, CancellationToken ct)
    {
        using var host = CreateDocumentCommandHost(services => services.AddMediator(), addRuntimeBackgroundServices: false);
        await using var scope = host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>().Database;
        var store = scope.ServiceProvider.GetRequiredService<IDocumentMaintenanceControlStore>();
        const string reason = "Synthetic operator reason.";
        if (!withinTransaction)
        {
            return await store.Apply(command, reason, ct);
        }

        return await database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await database.BeginTransactionAsync(ct);
            return await store.Apply(command, reason, ct);
        });
    }

    /// <summary>Stages removal history on a write context that is never saved and counts the staged entries.</summary>
    public int StageRemovalHistory(
        IEnumerable<(Guid RecordId, Guid? LineageId)> removed, Func<Guid, Guid?, DateTimeOffset, Result<DocumentDispositionEntry>> create)
    {
        using var dbContext = CreateDbContext();
        DocumentDispositionHistoryLog.RecordRemovals(dbContext, removed, create, TimeProvider.System.GetUtcNow().UtcDateTime);
        return dbContext.ChangeTracker.Entries<DocumentDispositionEntry>().Count();
    }

    /// <summary>Stages idempotency purge history on a write context that is never saved and counts the staged entries.</summary>
    public int StageIdempotencyPurgeHistory(IEnumerable<(string Scope, string Key, Guid? LineageId)> purged)
    {
        using var dbContext = CreateDbContext();
        DocumentDispositionHistoryLog.RecordIdempotencyPurges(dbContext, purged, TimeProvider.System.GetUtcNow());
        return dbContext.ChangeTracker.Entries<DocumentDispositionEntry>().Count();
    }

    /// <summary>Dispatches a control through the production Admin mediator and transaction behavior.</summary>
    public async Task<Result> ControlMaintenance(ControlDocumentMaintenanceCommand command, CancellationToken ct) =>
        await ControlMaintenanceAt(connectionString, command, ct);

    /// <summary>Dispatches the production control under the requested disposable runtime login.</summary>
    internal static async Task<Result> ControlMaintenanceAt(
        string databaseConnectionString, ControlDocumentMaintenanceCommand command, CancellationToken ct)
    {
        using var host = CreateDocumentCommandHost(databaseConnectionString, services => services.AddMediator(),
            addRuntimeBackgroundServices: false);
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, ct);
    }

    /// <summary>Reads the durable schedule and its private audit from separate connections.</summary>
    public async Task<(PostgreSqlJobSchedule Schedule, DocumentMaintenanceControlAudit[] Audit)> ReadMaintenanceControl(
        DocumentMaintenanceJob job, CancellationToken ct)
    {
        using var host = CreateDocumentCommandHost();
        var scheduler = host.Services.GetRequiredService<PostgreSqlJobScheduler>();
        var schedule = await scheduler.ReadJob(DocumentMaintenanceSchedule.GetJobName(job), ct);
        await using var dbContext = CreateDbContext();
        var audit = await dbContext.Set<DocumentMaintenanceControlAudit>().AsNoTracking()
            .Where(record => record.Job == job).ToArrayAsync(ct);
        return (schedule ?? throw new InvalidOperationException("The test schedule was not registered."), audit);
    }

    /// <summary>Rejects or allows inserts into the private audit table in this test database.</summary>
    public async Task SetMaintenanceControlAuditRejected(bool reject, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        var sql = reject
            ? """ALTER TABLE "document_maintenance".control_audit ADD CONSTRAINT reject_test_control CHECK (false) NOT VALID """
            : """ALTER TABLE "document_maintenance".control_audit DROP CONSTRAINT reject_test_control """;
        _ = await dbContext.Database.ExecuteSqlRawAsync(sql, ct);
    }

    /// <summary>Reads one job's retained batches through the production Operations query.</summary>
    public async Task<GetDocumentMaintenanceTimelineDto> ReadMaintenanceTimeline(
        DocumentMaintenanceJob job, int pageSize, DocumentMaintenanceRunCursorDto? before, CancellationToken ct)
    {
        using var host = CreateDocumentCommandHost(services => services.AddMediator(), addRuntimeBackgroundServices: false);
        await using var scope = host.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IDocumentMaintenanceTimelineQuery>();
        return await query.Read(job, pageSize, before, ct);
    }

    /// <summary>Reads a job's persisted scheduler executions through the registered Operations query.</summary>
    internal async Task<GetDocumentMaintenanceExecutionsDto> ReadMaintenanceExecutions(
        DocumentMaintenanceJob job, int pageSize, DocumentMaintenanceExecutionCursorDto? before, CancellationToken ct)
    {
        using var host = CreateDocumentCommandHost(services => services.AddMediator(), addRuntimeBackgroundServices: false);
        await using var scope = host.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IDocumentMaintenanceExecutionsQuery>();
        return await query.ReadExecutions(job, pageSize, before, ct);
    }

    /// <summary>Resets the mutable tables while preserving document audit records.</summary>
    public async Task ResetMutableDataPreservingDocumentAudits(CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await PostgreSqlPublicSchemaReset.Reset(connection, ["DocumentAuditRecords"], ct);
    }

    /// <summary>Attempts to clear the captured Branding revision of a stored document.</summary>
    public async Task ClearBrandingSourceRevision(Guid documentId, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        _ = await dbContext.Database.ExecuteSqlAsync(
            $"""UPDATE "DocumentDrafts" SET "BrandingSourceRevision" = NULL WHERE "Id" = {documentId}""",
            ct);
    }

    /// <summary>Migrates the database and stores a tour document lineage without seeding any booking.</summary>
    public async Task SaveTourDocument(DocumentLineage lineage, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
        dbContext.DocumentLineages.Add(lineage);
        await dbContext.SaveEntities(ct);
    }

    /// <summary>Overwrites the booking and tour of one stored lineage or revision with raw SQL.</summary>
    /// <param name="lineage">Whether to update the lineage row; otherwise the revision row is updated.</param>
    /// <param name="id">The lineage or revision identifier.</param>
    /// <param name="bookingId">The booking to store.</param>
    /// <param name="tourId">The tour to store.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task UpdateDocumentSource(bool lineage, Guid id, Guid? bookingId, Guid? tourId, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        _ = lineage
            ? await dbContext.Database.ExecuteSqlAsync(
                $"""UPDATE "DocumentLineages" SET "BookingId" = {bookingId}, "TourId" = {tourId} WHERE "Id" = {id}""",
                ct)
            : await dbContext.Database.ExecuteSqlAsync(
                $"""UPDATE "DocumentDrafts" SET "BookingId" = {bookingId}, "TourId" = {tourId} WHERE "Id" = {id}""",
                ct);
    }

    /// <summary>Overwrites the actor id of one document audit record with raw SQL.</summary>
    public async Task UpdateAuditActor(Guid id, string actorId, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        _ = await dbContext.Database.ExecuteSqlAsync(
            $"UPDATE \"DocumentAuditRecords\" SET \"ActorId\" = {actorId} WHERE \"Id\" = {id}",
            ct);
    }

    /// <summary>Deletes one document audit record with raw SQL.</summary>
    public async Task DeleteAuditRecord(Guid id, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        _ = await dbContext.Database.ExecuteSqlAsync(
            $"DELETE FROM \"DocumentAuditRecords\" WHERE \"Id\" = {id}",
            ct);
    }

    /// <summary>Removes all document audit records.</summary>
    public async Task TruncateAuditRecords(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        _ = await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE \"DocumentAuditRecords\"",
            ct);
    }

    /// <summary>Inserts an audit record that names a document but carries no lineage stamp, bypassing the store.</summary>
    public async Task InsertAuditRecordWithoutLineageStamp(Guid id, Guid documentId, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        _ = await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "DocumentAuditRecords"
                ("Id", "ActorId", "DocumentId", "Operation", "Outcome", "ReasonCode", "CorrelationId", "OccurredAtUtc", "RetentionExpiresAt")
            VALUES ({id}, 'actor', {documentId}, 'Generate', 'Succeeded', 'None', 'corr', {now}, {now.AddMonths(24)})
            """,
            ct);
    }

    /// <summary>
    /// Appends the record through the audit trail sink during a plain SaveChanges, as the save pipeline does after the
    /// pre-save stamp has run, and returns the stored lineage stamp.
    /// </summary>
    public async Task<Guid?> AppendAuditThroughSinkAndReadLineage(DocumentAuditRecord record, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        using (CurrentSaveChangesDbContext.Enter(dbContext))
        {
            await new DocumentAuditTrailSink().Append(record, ct);
        }

        _ = await dbContext.SaveChangesAsync(ct);
        return await dbContext.DocumentAuditRecords
            .Where(audit => audit.Id == record.Id)
            .Select(audit => EF.Property<Guid?>(audit, "DocumentLineageId"))
            .SingleAsync(ct);
    }

    /// <summary>Returns whether the partial retention index on unfinalized drafts exists.</summary>
    public async ValueTask<bool> HasRetentionIndex(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        var count = await dbContext.Database.SqlQueryRaw<int>(
                """
                SELECT COUNT(*)::int AS "Value"
                FROM pg_indexes
                WHERE schemaname = 'public'
                  AND tablename = 'DocumentDrafts'
                  AND indexname = 'IX_DocumentDrafts_RetentionExpiresAt_Unfinalized'
                  AND indexdef LIKE '%WHERE ("FinalizedAt" IS NULL)%'
                """)
            .SingleAsync(ct);

        return count == 1;
    }

    /// <summary>Migrates the database to the latest and inserts one raw idempotency entry without a retention owner.</summary>
    public async Task SeedIdempotencyEntry(
        string scope,
        string key,
        DateTimeOffset startedAt,
        DateTimeOffset? completedAt,
        CancellationToken ct) => await SeedIdempotencyEntry(scope, key, startedAt, completedAt, retentionOwner: null, ct);

    /// <summary>Migrates the database to the latest and inserts one raw idempotency entry owned by a lineage, or by none.</summary>
    public async Task SeedIdempotencyEntry(
        string scope,
        string key,
        DateTimeOffset startedAt,
        DateTimeOffset? completedAt,
        string? retentionOwner,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);

        var state = completedAt is null ? "Started" : "Completed";
        _ = await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "messaging"."idempotency_keys" ("Scope", "Key", "State", "StartedAt", "CompletedAt", "RetentionOwner")
            VALUES ({scope}, {key}, {state}, {startedAt}, {completedAt}, {retentionOwner})
            """,
            ct);
    }

    /// <summary>
    /// Migrates the database to the latest and inserts <paramref name="count"/> raw idempotency entries of one scope and
    /// owner in one statement, keyed <c>{keyPrefix}000</c>, <c>{keyPrefix}001</c> and so on.
    /// </summary>
    public async Task SeedIdempotencyEntries(
        string scope,
        string keyPrefix,
        int count,
        DateTimeOffset startedAt,
        DateTimeOffset? completedAt,
        string? retentionOwner,
        CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);

        var state = completedAt is null ? "Started" : "Completed";
        _ = await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "messaging"."idempotency_keys" ("Scope", "Key", "State", "StartedAt", "CompletedAt", "RetentionOwner")
            SELECT {scope}, {keyPrefix} || lpad(entry::text, 3, '0'), {state}, {startedAt}, {completedAt}, {retentionOwner}
            FROM generate_series(0, {count} - 1) AS entry
            """,
            ct);
    }

    /// <summary>Purges document idempotency entries at or before the cutoff and returns how many were removed.</summary>
    public async Task<int> PurgeExpiredIdempotencyEntries(DateTimeOffset cutoff, CancellationToken ct) =>
        (await PurgeExpiredIdempotencyEntries(cutoff, NoHeldLineages.Filter, ct)).Purged;

    /// <summary>Purges document idempotency entries at or before the cutoff with the given hold filter and returns the counts.</summary>
    public async Task<DocumentPurgeCounts> PurgeExpiredIdempotencyEntries(DateTimeOffset cutoff, HeldDocumentLineages heldLineages, CancellationToken ct)
    {
        await using var harness = DocumentHoldPostgreSqlHarness.Create(ConnectionString, enableRetryOnFailure: false);
        return await harness.PurgeIdempotency(cutoff, heldLineages, ct);
    }

    /// <summary>Returns the keys of the remaining idempotency entries.</summary>
    public async Task<string[]> GetIdempotencyKeys(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.Database
            .SqlQueryRaw<string>("""SELECT "Key" AS "Value" FROM "messaging"."idempotency_keys" ORDER BY "Key" """)
            .ToArrayAsync(ct);
    }

    /// <summary>Waits until a session of the scenario database is blocked waiting for a lock.</summary>
    public async Task WaitForBlockedSession(CancellationToken ct) => await WaitForSessionLockState(blocked: true, ct);

    /// <summary>Waits until the worker has cancelled its blocked database command.</summary>
    internal async Task WaitForUnblockedSessions(CancellationToken ct) => await WaitForSessionLockState(blocked: false, ct);

    private async Task WaitForSessionLockState(bool blocked, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(blocked ? 30 : 40));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(20));
        do
        {
            await using var dbContext = CreateDbContext();
            var hasBlockedSession = await dbContext.Database
                .SqlQueryRaw<bool>(
                    """
                    SELECT EXISTS (
                        SELECT 1 FROM pg_stat_activity
                        WHERE datname = current_database()
                          AND wait_event_type = 'Lock') AS "Value"
                    """)
                .SingleAsync(timeout.Token);
            if (hasBlockedSession == blocked)
            {
                return;
            }
        }
        while (await timer.WaitForNextTickAsync(timeout.Token));
    }

    /// <summary>Disposes the fixture-issued database.</summary>
    public async ValueTask DisposeAsync() => await database.DisposeAsync();

    private async Task<Exception?> CaptureConcurrentInitialSave(
        DocumentDraft document,
        DocumentSaveBarrierInterceptor barrier,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext(interceptor: barrier);
        dbContext.DocumentLineages.Add(DocumentLineage.Restore([document]));
        return await CaptureExpectedConflict(() => dbContext.SaveEntities(ct));
    }

    private async Task<Exception?> CaptureConcurrentReplacementSave(
        Guid documentId,
        DateTime createdAt,
        DocumentSaveBarrierInterceptor barrier,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext(interceptor: barrier);
        var lineage = await new DocumentStore(dbContext).GetByDocumentId(documentId, ct);
        var loadedLineage = lineage.ShouldNotBeNull();
        var replacement = loadedLineage.CreateRevision(
            documentId,
            DocumentDraftInfrastructureTestData.CreateContent("2"),
            createdAt,
            DocumentDraftInfrastructureTestData.CreateAuditContext());
        replacement.IsSuccess.ShouldBeTrue();
        loadedLineage.ClearDomainEvents();
        return await CaptureExpectedConflict(() => dbContext.SaveEntities(ct));
    }

    private async Task<Exception?> CaptureConcurrentLineageMutation(
        Guid documentId,
        Func<DocumentLineage, Result> mutation,
        DocumentSaveBarrierInterceptor barrier,
        CancellationToken ct)
    {
        await using var dbContext = CreateDbContext(interceptor: barrier);
        var lineage = await new DocumentStore(dbContext).GetByDocumentId(documentId, ct);
        var loadedLineage = lineage.ShouldNotBeNull();
        mutation(loadedLineage).IsSuccess.ShouldBeTrue();
        loadedLineage.ClearDomainEvents();
        return await CaptureExpectedConflict(() => dbContext.SaveEntities(ct));
    }

    private static async Task LoadAndMutateLineage(
        AdminWriteDbContext dbContext,
        Guid documentId,
        Func<DocumentLineage, Result> mutation,
        CancellationToken ct)
    {
        var lineage = await new DocumentStore(dbContext).GetByDocumentId(documentId, ct);
        var loadedLineage = lineage.ShouldNotBeNull();
        mutation(loadedLineage).IsSuccess.ShouldBeTrue();
        loadedLineage.ClearDomainEvents();
    }

    private static async Task<Exception?> CaptureExpectedConflict(Func<Task> save)
    {
        try
        {
            await save();
            return null;
        }
        catch (Exception exception) when (exception is DocumentRevisionConflictException or DbUpdateConcurrencyException)
        {
            return exception;
        }
    }

    private static async Task<Result<Guid>> CaptureSameKeyGeneration(
        DocumentDraft document,
        IdempotencyScope scope,
        IdempotencyKey key,
        string requestFingerprint,
        TaskCompletionSource competingAttemptCompleted,
        IServiceProvider serviceProvider,
        CancellationToken ct)
    {
        var idempotencyStore = serviceProvider.GetRequiredService<IIdempotencyStore>();
        var dbContext = serviceProvider.GetRequiredService<AdminWriteDbContext>();
        var coordinator = new DocumentCommandIdempotency(idempotencyStore, dbContext, TimeProvider.System);
        var existing = await coordinator.GetExistingResult(scope, key, requestFingerprint, ct);
        if (existing is { } replay)
        {
            return replay;
        }

        var operationWasInvoked = false;
        var result = await coordinator.Execute(
            scope,
            key,
            requestFingerprint,
            Guid.CreateVersion7(),
            async () =>
            {
                operationWasInvoked = true;
                await competingAttemptCompleted.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
                var lineage = DocumentLineage.Restore([document]);
                dbContext.DocumentLineages.Add(lineage);
                var audit = DocumentAuditRecord.Create(
                    Guid.CreateVersion7().ToString("N"),
                    document.Id,
                    document.BookingId,
                    document.Revision,
                    DocumentAuditOperation.Generate,
                    DocumentAuditOutcome.Succeeded,
                    DocumentAuditReasonCode.ManualOperation,
                    Guid.CreateVersion7().ToString("N"),
                    document.CreatedAt).Value;
                dbContext.DocumentAuditRecords.Add(audit);
                return Result.Ok(document.Id);
            },
            ct);

        if (operationWasInvoked)
        {
            return result;
        }

        try
        {
            if (result.IsSuccess)
            {
                return result;
            }

            var auditContext = DocumentAuditContext.Create(
                Guid.CreateVersion7().ToString("N"),
                Guid.CreateVersion7().ToString("N")).Value;
            var auditWriter = new DocumentAuditWriter(
                new DocumentAuditStore(dbContext),
                dbContext,
                TimeProvider.System);
            var auditResult = await auditWriter.Add(
                auditContext,
                DocumentAuditOperation.Generate,
                null,
                document.BookingId,
                null,
                DocumentAuditOutcome.Rejected,
                DocumentAuditReasonCode.StateConflict,
                ct);
            return auditResult.IsFailure ? auditResult.ConvertError<Guid>() : result;
        }
        finally
        {
            competingAttemptCompleted.TrySetResult();
        }
    }

    private static PurgeExpiredDocumentAuditsCommandHandler CreateAuditPurgeHandler(
        AdminWriteDbContext dbContext,
        IUnitOfWork unitOfWork,
        DateTime now)
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(now));
        var gate = new DocumentHoldGate(new FakeDispositionHoldGuard(), new InMemoryDispositionHoldStore(), clock);
        return new PurgeExpiredDocumentAuditsCommandHandler(
            new DocumentAuditStore(dbContext),
            unitOfWork,
            dbContext,
            gate,
            clock);
    }

    /// <summary>Gets the connection string of the scenario database.</summary>
    internal string ConnectionString => connectionString;

    private AdminWriteDbContext CreateDbContext(
        bool enableRetryOnFailure = false,
        IInterceptor? interceptor = null)
    {
        var services = new ServiceCollection();
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIdempotencyStore<AdminWriteDbContext>();
        services.AddAdminDispositionHolds();
        services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        services.AddPostgreSqlIntegrationEventTransportProducer<AdminWriteDbContext>(IntegrationEventConsumerNames.Catalog);
        using var provider = services.BuildServiceProvider();
        var configurations = provider.GetServices<IDbContextConfiguration<AdminWriteDbContext>>().ToArray();
        var options = new DbContextOptionsBuilder<AdminWriteDbContext>()
            .UseNpgsql(connectionString, npgsqlOptions =>
            {
                if (enableRetryOnFailure)
                {
                    npgsqlOptions.EnableRetryOnFailure();
                }
            })
            .Options;

        if (interceptor is not null)
        {
            options = new DbContextOptionsBuilder<AdminWriteDbContext>(options)
                .AddInterceptors(interceptor)
                .Options;
        }

        return new AdminWriteDbContext(options, configurations);
    }

    private AdminReadDbContext CreateReadDbContext()
    {
        var options = new DbContextOptionsBuilder<AdminReadDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new AdminReadDbContext(options);
    }

    private static async Task SeedBookings(
        AdminWriteDbContext dbContext,
        IEnumerable<Guid> bookingIds,
        BookingStatus bookingStatus,
        CancellationToken ct)
    {
        foreach (var bookingId in bookingIds.Distinct())
        {
            var tourId = Guid.CreateVersion7();
            var customer = EntityBuilders.BuildCustomer(new CustomerOptions(Email: $"{bookingId:N}@example.test"));
            dbContext.Customers.Add(customer);
            _ = await dbContext.SaveChangesAsync(ct);
            var bookingDate = TimeProvider.System.GetUtcNow().UtcDateTime;
            var tourIdentifier = $"document-fixture-{tourId:N}";

            _ = await dbContext.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "Tours" (
                    "Id", "Identifier", "Name", "StartDate", "EndDate", "Price",
                    "DoubleRoomSupplementPrice", "RegularBikePrice", "EBikePrice", "Currency",
                    "MinCustomers", "MaxCustomers", "IncludedServices")
                VALUES (
                    {tourId}, {tourIdentifier}, {tourIdentifier}, {bookingDate.AddDays(30)},
                    {bookingDate.AddDays(37)}, 0, 0, 0, 0, 'USD', 1, 1, ARRAY['Document']);
                """,
                ct);

            _ = await dbContext.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "Booking" (
                    "Id", "TourId", "BasePrice", "RoomType", "RoomAdditionalCost",
                    "PrincipalCustomer_CustomerId", "PrincipalCustomer_BikeType", "PrincipalCustomer_BikePrice",
                    "Discount_Type", "Discount_Amount", "BookingDate", "Status")
                VALUES (
                    {bookingId}, {tourId}, 0, 'DoubleOccupancy', 0, {customer.Id}, 'Regular', 0, 'None', 0,
                    {bookingDate}, {bookingStatus.ToString()});
                """,
                ct);
        }
    }

    private static DocumentLineage[] CreateLineages(IEnumerable<DocumentDraft> documents) =>
        [.. documents
            .GroupBy(document => document.DocumentLineageId)
            .Select(group => DocumentLineage.Restore(group))];
}
