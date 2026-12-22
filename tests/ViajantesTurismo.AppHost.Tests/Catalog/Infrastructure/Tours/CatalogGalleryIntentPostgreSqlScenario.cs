using SharedKernel.MalwareScanning;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using SharedKernel.BuildingBlocks;
using SharedKernel.ContentRights;
using SharedKernel.EventSourcing;
using SharedKernel.Idempotency;
using SharedKernel.IntegrationTesting;
using SharedKernel.MalwareScanning.ClamAv;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.ObjectStorage;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Application.IntegrationEvents;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Catalog.Testing.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure.Tours;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Uses the real Catalog journal, EF outbox and event store on a disposable database.</summary>
internal sealed class CatalogGalleryIntentPostgreSqlScenario(
    ServiceProvider provider, AsyncServiceScope scope, string connectionString) : IAsyncDisposable
{
    private PostgreSqlTestDatabaseLease? ownedDatabase;

    /// <summary>Gets the connection string of the Catalog database this scenario uses.</summary>
    public string ConnectionString => connectionString;

    /// <summary>Gets the data source of the database that this scenario issued and owns.</summary>
    public NpgsqlDataSource DataSource => ownedDatabase?.DataSource
        ?? throw new InvalidOperationException("Only a scenario that issued its own database has a data source.");

    /// <summary>Gets the scoped Catalog database.</summary>
    public CatalogDbContext Database => scope.ServiceProvider.GetRequiredService<CatalogDbContext>();

    /// <summary>Gets the initialized Catalog event store.</summary>
    public IEventStore Events => scope.ServiceProvider.GetRequiredService<IEventStore>();

    /// <summary>Gets the persistent placement journal.</summary>
    public ICatalogGalleryPlacementIntentStore Intents => scope.ServiceProvider.GetRequiredService<ICatalogGalleryPlacementIntentStore>();

    /// <summary>Gets the tour read model store.</summary>
    public ICatalogTourReadModelStore Tours => scope.ServiceProvider.GetRequiredService<ICatalogTourReadModelStore>();

    /// <summary>Gets the Catalog media image store.</summary>
    public IPublicMediaImageStore Images => scope.ServiceProvider.GetRequiredService<IPublicMediaImageStore>();

    /// <summary>Gets the bounded Catalog photo options query.</summary>
    public ICatalogGalleryPhotoOptionsQuery PhotoOptions => scope.ServiceProvider.GetRequiredService<ICatalogGalleryPhotoOptionsQuery>();

    /// <summary>Gets the public Catalog album query.</summary>
    public ICatalogGalleryReadStore PublicGallery => scope.ServiceProvider.GetRequiredService<ICatalogGalleryReadStore>();

    /// <summary>Gets the administrator photo credit review workflow.</summary>
    public ContentCreditReviewService PhotoCredits => scope.ServiceProvider.GetRequiredService<ContentCreditReviewService>();

    /// <summary>Gets the service that authorizes and queues placements.</summary>
    public CatalogTourPresentationService Writer => scope.ServiceProvider.GetRequiredService<CatalogTourPresentationService>();

    /// <summary>Gets the store of uploaded images and their fingerprints.</summary>
    public IMediaImageUploadStore Uploads => scope.ServiceProvider.GetRequiredService<IMediaImageUploadStore>();

    /// <summary>Gets the permission check for gallery photo edits.</summary>
    public CatalogGalleryMutationGuard MutationGuard => scope.ServiceProvider.GetRequiredService<CatalogGalleryMutationGuard>();

    /// <summary>Reads the projected tour, which must exist.</summary>
    public async Task<CatalogTourDraftReadModel> ReadTour(Guid catalogTourId, CancellationToken ct)
    {
        var tour = await Tours.GetTour(catalogTourId, ct);
        return tour.ShouldNotBeNull();
    }

    /// <summary>Reads a stored image, which must exist.</summary>
    public async Task<PublicMediaImage> ReadImage(Guid imageId, CancellationToken ct)
    {
        var image = await Images.GetImage(imageId, ct);
        return image.ShouldNotBeNull();
    }

    /// <summary>Searches the photo choices of a tour, which must exist.</summary>
    public async Task<CatalogGalleryPhotoOptionsDto> SearchPhotoOptions(Guid catalogTourId, string? query, CancellationToken ct)
    {
        var options = await PhotoOptions.Search(catalogTourId, new CatalogGalleryPhotoOptionsRequest(query), ct);
        return options.ShouldNotBeNull();
    }

    /// <summary>Gets the read-only Operations view of the Catalog inbox.</summary>
    public ICatalogInboxOperationsQuery InboxOperations => scope.ServiceProvider.GetRequiredService<ICatalogInboxOperationsQuery>();

    /// <summary>Gets the durable tour withdrawal store.</summary>
    public ICatalogTourRetirementStore Retirements => scope.ServiceProvider.GetRequiredService<ICatalogTourRetirementStore>();

    /// <summary>Gets the internal Gallery placement reader registered by Catalog.</summary>
    internal CatalogGalleryProcessStatusReader ProcessStatus => scope.ServiceProvider.GetRequiredService<CatalogGalleryProcessStatusReader>();

    /// <summary>Gets the operations query used by the authenticated Gallery lookup.</summary>
    internal ICatalogGalleryOperationsQuery GalleryOperations => scope.ServiceProvider.GetRequiredService<ICatalogGalleryOperationsQuery>();

    /// <summary>Gets the registered audit for read-only Gallery operations.</summary>
    internal IGalleryOperationsAccessAudit AccessAudit => scope.ServiceProvider.GetRequiredService<IGalleryOperationsAccessAudit>();

    /// <summary>Reads the stored Gallery operations audit rows ordered by their access text.</summary>
    internal async Task<List<GalleryAccessAuditRow>> ReadAccessAudits(CancellationToken ct) =>
        await Database.Database.SqlQuery<GalleryAccessAuditRow>($"""
            SELECT "Access", "ActorId", "CatalogTourId", "Sequence", "WorkflowCorrelationId", "Found"
            FROM operations.gallery_access_audit ORDER BY "Access"
            """).ToListAsync(ct);

    /// <summary>Gets the runner that applies pending Catalog projections.</summary>
    public ProjectionRunner Runner => scope.ServiceProvider.GetRequiredService<ProjectionRunner>();

    /// <summary>Gets the tour projection for replaying a recorded event after outbox retention.</summary>
    public CatalogTourReadModelProjection TourProjection => scope.ServiceProvider.GetRequiredService<CatalogTourReadModelProjection>();

    /// <summary>Gets the local wake handler with its inbox decorator.</summary>
    public IIntegrationEventHandler<CatalogGalleryPlacementQueuedIntegrationEvent> Handler =>
        scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<CatalogGalleryPlacementQueuedIntegrationEvent>>();

    /// <summary>Delivers an Admin tour creation through the Catalog inbox decorator.</summary>
    public async ValueTask Deliver(AdminTourCreatedIntegrationEvent integrationEvent, CancellationToken ct) =>
        await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<AdminTourCreatedIntegrationEvent>>().Handle(integrationEvent, ct);

    /// <summary>Delivers an Admin tour retirement through the Catalog inbox decorator.</summary>
    public async ValueTask Deliver(AdminTourRetiredIntegrationEvent integrationEvent, CancellationToken ct) =>
        await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<AdminTourRetiredIntegrationEvent>>().Handle(integrationEvent, ct);

    /// <summary>Leaves the inbox entry of a delivery that stopped before it completed and, like the inbox handler, held nothing.</summary>
    public async ValueTask<IdempotencyStartResult> LeaveInterruptedDelivery(IdempotencyOperation operation, CancellationToken ct)
    {
        var services = scope.ServiceProvider;
        var inbox = services.GetRequiredKeyedService<IIdempotencyStore>(typeof(CatalogDbContext));
        var clock = services.GetRequiredService<TimeProvider>();
        return await inbox.TryStart(operation, clock.GetUtcNow(), lockDuration: TimeSpan.Zero, ct);
    }

    /// <summary>Captures the inbox state, row version and hash of all stored values for one operation.</summary>
    public async Task<string> GetInboxRowVersion(IdempotencyOperation operation, CancellationToken ct) =>
        await Database.Database.SqlQuery<string>($"""
            SELECT concat(inbox."State", '/', inbox.xmin::text, '/', encode(sha256(convert_to(to_jsonb(inbox)::text, 'UTF8')), 'hex')) AS "Value"
            FROM messaging.idempotency_keys AS inbox
            WHERE inbox."Scope" = {operation.Scope.Value} AND inbox."Key" = {operation.Key.Value}
            """).SingleAsync(ct);

    /// <summary>Reads durable duplicate observations for the exact Catalog delivery.</summary>
    public async Task<IntegrationEventInboxDuplicatePage> ReadInboxDuplicates(Guid eventId, CancellationToken ct) =>
        await IntegrationEventInboxDuplicates.ReadPage(Database, IntegrationEventConsumerNames.Catalog, eventId, limit: 1, cursor: null, ct);

    /// <summary>Seeds a draft Catalog tour with its empty gallery.</summary>
    public async Task<CatalogTour> SeedDraft(CancellationToken ct) =>
        await SeedDraft("andes", "Andes", ct);

    /// <summary>Seeds a distinct draft for a second tour in the same database.</summary>
    public async Task<CatalogTour> SeedDraft(string identifier, string title, CancellationToken ct)
    {
        var tour = await AppendDraft(identifier, title, ct);
        await Runner.Project(ct);
        return tour;
    }

    /// <summary>Seeds a distinct draft in the database of a running application, whose own worker projects it.</summary>
    public async Task<CatalogTour> SeedDraftInRunningApplication(string identifier, string title, CancellationToken ct)
    {
        var tour = await AppendDraft(identifier, title, ct);
        _ = await Eventually.Until(async ct => await Tours.GetTour(tour.Id, ct), TimeSpan.FromSeconds(30), ct);
        return tour;
    }

    /// <summary>Names the Catalog inbox entry of the delivery of one placement wake.</summary>
    /// <param name="wakeEventId">The identifier of the wake.</param>
    public static IdempotencyOperation WakeOperation(Guid wakeEventId) => new(
        IdempotencyScope.From($"catalog.integration-event.{CatalogGalleryPlacementQueuedIntegrationEvent.EventType}.v{CatalogGalleryPlacementQueuedIntegrationEvent.EventVersion}"),
        IdempotencyKey.From(wakeEventId.ToString("N")));

    /// <summary>Reads the actual keyed Catalog inbox in this test scope.</summary>
    public async ValueTask<IdempotencyEntry?> ReadInbox(IdempotencyOperation operation, CancellationToken ct) =>
        await scope.ServiceProvider.GetRequiredKeyedService<IIdempotencyStore>(typeof(CatalogDbContext)).Get(operation, ct);

    /// <summary>Queues one real photo placement and returns its durable journal identity.</summary>
    public async Task<(Guid IntentId, long Sequence)> QueuePhoto(Guid tourId, CancellationToken ct)
    {
        var filename = $"{tourId:N}.jpg";
        var photo = PublicMediaImageTestFactory.CreateReadyImage(tourId, filename, filename, $"sha256:{tourId:N}", "Fixture");
        await Images.Upsert(photo, GalleryEditPermit.Unrestricted, ct);
        var sequence = (await Writer.QueueGallery(tourId, [photo.Id], photo.Id, 1, 0, canPublish: false, ct)).Value;
        var intent = await Intents.GetIntent(tourId, sequence, ct);
        return (intent.ShouldNotBeNull().Id, sequence);
    }

    /// <summary>Stores the photo and queues it as the cover of a new tour's gallery; returns the answer and the wake it queued.</summary>
    public async Task<(Result<long> Accepted, CatalogGalleryPlacementQueuedIntegrationEvent Wake)> QueuePlacement(
        Guid tourId, PublicMediaImage photo, CancellationToken ct)
    {
        await Images.Upsert(photo, GalleryEditPermit.Unrestricted, ct);
        var accepted = await Writer.QueueGallery(tourId, [photo.Id], photo.Id, 1, 0, canPublish: false, ct);
        var intent = await Intents.GetIntent(tourId, accepted.Value, ct);
        return (accepted, await GetWake(intent.ShouldNotBeNull().Id, ct));
    }

    /// <summary>Queues a gallery for the current tour revision and applies it.</summary>
    public async Task PlaceGallery(Guid tourId, IReadOnlyList<Guid> photoIds, Guid? coverId, bool canPublish, CancellationToken ct)
    {
        var observed = (await Writer.GetGalleryEditorState(tourId, placementSequence: null, canPublish, ct)).Value;
        var queued = await Writer.QueueGallery(
            tourId, photoIds, coverId, observed.StreamVersion, observed.AcceptedPlacementSequence, canPublish, ct);
        await Writer.ApplyGalleryIntents(tourId, queued.Value, ct);
    }

    /// <summary>Seeds the stream and projection of a tour ready to publish.</summary>
    public async Task<CatalogTour> SeedPublishableDraft(CancellationToken ct)
    {
        var tour = await SeedDraft(ct);
        var update = new CatalogTourPresentationUpdate(tour.Title, tour.Slug, "Ride the Andes.", "", "", "", "");
        var prepared = await Writer.UpdatePresentation(tour.Id, update, 1, ct);
        prepared.IsSuccess.ShouldBeTrue();
        return tour;
    }

    /// <summary>Records a reviewed credit for a photo through the real review workflow and advances it to a review state.</summary>
    /// <param name="imageId">The credited photo.</param>
    /// <param name="creatorName">The public credit name.</param>
    /// <param name="status">The recorded, approved or published state to reach.</param>
    /// <param name="ct">The cancellation token.</param>
    public async Task ReviewPhotoCredit(Guid imageId, string creatorName, ContentCreditStatus status, CancellationToken ct)
    {
        var fields = new ContentCreditFields(creatorName, ContentCreditEntityKind.Person, "Sunrise over Serra",
            WebUrl.Restore("https://archive.example.org/photos/serra"), ContentLicenseKind.CcBy,
            WebUrl.Restore("https://creativecommons.org/licenses/by/4.0/"));
        var recorded = await PhotoCredits.Record(imageId, fields, null, "sole-admin", ct);
        recorded.IsSuccess.ShouldBeTrue();
        if (status is ContentCreditStatus.Approved or ContentCreditStatus.Published)
        {
            var approved = await PhotoCredits.Approve(imageId, static _ => true, "sole-admin", ct);
            approved.IsSuccess.ShouldBeTrue();
        }

        if (status is ContentCreditStatus.Published)
        {
            var published = await PhotoCredits.Publish(imageId, static _ => true, "sole-admin", ct);
            published.IsSuccess.ShouldBeTrue();
        }
    }

    /// <summary>Delivers the real Admin retirement event to Catalog.</summary>
    public async ValueTask Retire(CatalogTour tour, CancellationToken ct) =>
        await Deliver(
            new AdminTourRetiredIntegrationEvent(Guid.CreateVersion7(), scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow(),
                tour.AdminTourId, Guid.CreateVersion7()), ct);

    /// <summary>Runs the guarded API upload path with the real journal and EF upload transaction.</summary>
    public async ValueTask<Result<MediaImageUploadIntakeResult>> AcceptUpload(
        Guid tourId, MediaImageUploadIntakeRequest request, IMalwareScanner scanner, IObjectStore objects, CancellationToken ct)
    {
        await using var uploadScope = provider.CreateAsyncScope();
        var services = uploadScope.ServiceProvider;
        var guard = services.GetRequiredService<CatalogGalleryMutationGuard>();
        var permission = await guard.Check([tourId], canPublish: false, ct);
        var options = Options.Create(new MediaUploadValidationOptions());
        var intake = new MediaImageUploadIntake(
            new MediaUploadValidator(options.Value),
            scanner,
            objects,
            services.GetRequiredService<IMediaImageUploadStore>(),
            services.GetRequiredService<IIntegrationEventOutbox>(),
            options,
            NullLogger<MediaImageUploadIntake>.Instance,
            services.GetRequiredService<TimeProvider>());
        return await intake.Accept(request with
        {
            TourLinks = [new MediaImageTourLink(tourId)],
            GalleryPermit = permission.Value
        }, ct);
    }

    /// <summary>Advances the clock by the one second after which a failed message is delivered again.</summary>
    public DateTimeOffset AdvanceToNextDelivery()
    {
        var clock = (FakeTimeProvider)scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var instant = clock.CurrentInstant + TimeSpan.FromSeconds(1);
        clock.CurrentInstant = instant.AddTicks(-(instant.UtcTicks % TimeSpan.TicksPerMicrosecond));
        return clock.CurrentInstant;
    }

    /// <summary>Starts from a new, migrated and empty Catalog database that the scenario owns and drops.</summary>
    public static async ValueTask<CatalogGalleryIntentPostgreSqlScenario> WithEmptyCatalog(HostedTestFixture shared, CancellationToken ct)
    {
        var database = await shared.Databases.Create(ct);
        try
        {
            var scenario = await Create(database.ConnectionString, ct);
            scenario.ownedDatabase = database;
            return scenario;
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }
    }

    /// <summary>Opens another independent application instance on the same database, for concurrent callers.</summary>
    public async ValueTask<CatalogGalleryIntentPostgreSqlScenario> OpenPeer(CancellationToken ct) => await Create(connectionString, ct);

    /// <summary>Creates an isolated scenario with the Catalog migrations and event-store schema applied.</summary>
    public static async ValueTask<CatalogGalleryIntentPostgreSqlScenario> Create(string connectionString, CancellationToken ct)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{ResourceNames.CatalogDatabase}"] = connectionString,
            [ClamAvMalwareScannerConfigurationKeys.DisabledConfigurationKey] = bool.TrueString
        });
        builder.AddCatalogInfrastructure(addOutboxRelay: false);
        builder.Services.AddSingleton<TimeProvider>(new FakeTimeProvider(TimeProvider.System.GetUtcNow()));
        var provider = builder.Services.BuildServiceProvider();
        var scenario = new CatalogGalleryIntentPostgreSqlScenario(provider, provider.CreateAsyncScope(), connectionString);
        try
        {
            await scenario.Database.Database.MigrateAsync(ct);
            return scenario;
        }
        catch
        {
            await scenario.DisposeAsync();
            throw;
        }
    }

    /// <summary>Counts durable outbox rows in the scenario database.</summary>
    public async Task<long> CountOutbox(CancellationToken ct) =>
        await Database.Database.SqlQueryRaw<long>("""SELECT COUNT(*) AS "Value" FROM messaging.outbox_messages""").SingleAsync(ct);

    /// <summary>Writes an unset-metadata control through the original Catalog outbox overload.</summary>
    public async Task<Guid> EnqueueUncorrelatedWake(Guid tourId, long sequence, CancellationToken ct)
    {
        var services = scope.ServiceProvider;
        var outbox = services.GetRequiredService<IIntegrationEventOutbox>();
        var clock = services.GetRequiredService<TimeProvider>();
        var wake = new CatalogGalleryPlacementQueuedIntegrationEvent(Guid.CreateVersion7(), clock.GetUtcNow(), tourId, sequence);
        await outbox.Enqueue(wake, ct);
        _ = await Database.SaveChangesAsync(ct);
        return wake.EventId;
    }

    /// <summary>Reads the stored workflow column by exact wake identity and type, including on an older schema.</summary>
    public async Task<Guid?> ReadWakeWorkflowId(Guid wakeId, CancellationToken ct)
    {
        var eventId = wakeId.ToString("D");
        var eventType = CatalogGalleryPlacementQueuedIntegrationEvent.EventType;
        var eventVersion = CatalogGalleryPlacementQueuedIntegrationEvent.EventVersion;
        return await Database.Database.SqlQuery<Guid?>($"""
            SELECT (to_jsonb(wake) ->> 'WorkflowCorrelationId')::uuid AS "Value"
            FROM messaging.outbox_messages AS wake
            WHERE wake."EventId" = {eventId} AND wake."EventType" = {eventType} AND wake."EventVersion" = {eventVersion}
            """).SingleAsync(ct);
    }

    /// <summary>Reads the actual queued wake by its persistent outbox identity and contract type.</summary>
    public async Task<CatalogGalleryPlacementQueuedIntegrationEvent> GetWake(Guid intentId, CancellationToken ct)
    {
        var eventId = intentId.ToString("D");
        var eventType = CatalogGalleryPlacementQueuedIntegrationEvent.EventType;
        var eventVersion = CatalogGalleryPlacementQueuedIntegrationEvent.EventVersion;
        var payload = await Database.Database.SqlQuery<string>($"""
            SELECT "Payload" AS "Value" FROM messaging.outbox_messages
            WHERE "EventId" = {eventId} AND "EventType" = {eventType} AND "EventVersion" = {eventVersion}
            """).SingleAsync(ct);

        return JsonSerializer.Deserialize(payload, CatalogIntegrationEventJsonContext.Default.CatalogGalleryPlacementQueuedIntegrationEvent)
            ?? throw new InvalidOperationException("The placement wake payload is missing.");
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await scope.DisposeAsync();
        await provider.DisposeAsync();
        if (ownedDatabase is not null)
        {
            await ownedDatabase.DisposeAsync();
        }
    }

    private async Task<CatalogTour> AppendDraft(string identifier, string title, CancellationToken ct)
    {
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), identifier, title, Guid.CreateVersion7());
        var stream = CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId);
        await Events.Append(stream, ExpectedStreamRevision.NoStream, tour.GetUncommittedEvents(), ct);
        return tour;
    }
}
