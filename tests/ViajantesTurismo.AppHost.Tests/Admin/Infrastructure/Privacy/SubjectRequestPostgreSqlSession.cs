using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using SharedKernel.AuditTrail;
using SharedKernel.DispositionHold;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Idempotency.EntityFrameworkCore;
using SharedKernel.Mediator;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingDetails;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Application.Tours.Settings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Customers;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Admin.Infrastructure.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Staff;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>Runs data-subject request commands through the real mediator, transaction, hold guard and stores on PostgreSQL.</summary>
internal sealed class SubjectRequestPostgreSqlSession : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    private SubjectRequestPostgreSqlSession(ServiceProvider provider) => _provider = provider;

    /// <summary>Builds a session over a migrated database.</summary>
    /// <param name="connectionString">The database connection string.</param>
    /// <param name="configure">Adds or replaces services for one test, or <see langword="null" />.</param>
    /// <returns>The session.</returns>
    public static SubjectRequestPostgreSqlSession Create(string connectionString, Action<IServiceCollection>? configure = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.AddApplication();
        var services = builder.Services;
        services.AddMediator();
        services.AddUniqueViolationHandling(AdminUniqueRules.Map);
        // WHY: the Branding projection tables belong to the Admin model that the migrations describe; only the store is replaced.
        services.AddBrandingProjectionPersistence();
        services.Replace(ServiceDescriptor.Singleton<SharedKernel.Branding.Projection.IBrandingProjectionStore, PaymentTestBrandingProjection>());
        services.AddSingleton(TimeProvider.System);
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIdempotencyStore<AdminWriteDbContext>();
        services.AddAdminDispositionHolds();
        InfrastructureDependencyInjection.AddAdminTourIntegrationEventContracts(services);
        services.AddIntegrationEvents<AdminWriteDbContext>()
            .WithOutbox()
            .WithPostgreSqlTransportProducer(IntegrationEventConsumerNames.Catalog);
        services.AddDbContext<AdminWriteDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
            services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, enableDevelopmentDiagnostics: false);
            options.UseRecordVersions();
        });
        services.AddScoped<DbContext>(provider => provider.GetRequiredService<AdminWriteDbContext>());
        services.AddDbContext<AdminReadDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .EnableServiceProviderCaching(false));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AdminWriteDbContext>());
        services.AddSingleton(new PaymentProtection(new EphemeralDataProtectionProvider()));
        services.AddScoped<PaymentHistoryStore>();
        services.AddScoped<IPaymentHistoryStore>(provider => provider.GetRequiredService<PaymentHistoryStore>());
        services.AddTourPersistence();
        services.AddScoped<ICustomerStore, CustomerStore>();
        services.AddScoped<IStaffDirectoryStore, StaffDirectoryStore>();
        services.AddSaveChangesAuditTrailSink<AdminWriteDbContext, StaffDirectoryAuditRecord>();
        services.AddScoped<ISubjectRequestCaseStore, SubjectRequestCaseStore>();
        services.AddScoped<ISubjectRecordStore, SubjectRecordStore>();
        services.AddScoped<IDocumentDispositionHistoryStore, DocumentDispositionHistoryStore>();
        services.AddDocumentPersistence();
        services.AddScoped<IDocumentAuditStore, DocumentAuditStore>();
        services.AddScoped<IDocumentHoldQuery, DocumentHoldQuery>();
        services.AddScoped<IDocumentHoldReleaseStore, DocumentHoldReleaseStore>();
        services.AddScoped<ISubjectRequestQuery, SubjectRequestQuery>();
        services.AddSaveChangesAuditTrailSink<AdminWriteDbContext, SubjectRequestAuditRecord>();
        services.AddSingleton<IAuditTrailSink<DocumentAuditRecord>, DocumentAuditTrailSink>();
        services.AddSaveChangesAuditTrailSink<AdminWriteDbContext, TourRetirementAuditRecord>();
        configure?.Invoke(services);
        return new SubjectRequestPostgreSqlSession(services.BuildServiceProvider());
    }

    /// <summary>Stores a document.</summary>
    /// <param name="document">The document.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task Seed(TravelDocument document, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        await DocumentInfrastructureTestData.Store(context, document, ct);
    }

    /// <summary>Reads the currency that the tour settings name for new tours.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The ISO 4217 code.</returns>
    public async Task<string> ReadDefaultTourCurrency(CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ITourSettingsQuery>().Read(ct)).DefaultCurrency;
    }

    /// <summary>Places a hold on a lineage through the real hold store.</summary>
    /// <param name="lineageId">The lineage.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task PlaceHold(Guid lineageId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var now = TimeProvider.System.GetUtcNow();
        var hold = Hold.Place(
            Guid.CreateVersion7(), DocumentHoldScopes.ForLineage(lineageId),
            HoldBasis.LegalClaim, "purpose-1", "authority-1", "admin-1", now, now, now.AddDays(30));
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync(global::System.Data.IsolationLevel.ReadCommitted, ct);
        await scope.ServiceProvider.GetRequiredService<IDispositionHoldStore>().Add(hold, ct);
        await context.SaveEntities(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>Completes a booking and gives it staff notes, so an erasure may proceed and clear them.</summary>
    /// <param name="bookingId">The booking.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task CompleteWithNotes(Guid bookingId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var tour = await scope.ServiceProvider.GetRequiredService<ITourStore>().GetByBookingId(bookingId, ct)
            ?? throw new InvalidOperationException("The hosted booking was not found.");
        if (tour.CompleteBooking(bookingId).IsFailure || tour.UpdateBookingNotes(bookingId, "Synthetic staff note").IsFailure)
        {
            throw new InvalidOperationException("The hosted booking could not be completed.");
        }

        await scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>().SaveEntities(ct);
    }

    /// <summary>Gives a booking a discount with a staff-written reason and no notes, then completes it.</summary>
    /// <param name="bookingId">The booking.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task CompleteWithDiscountReason(Guid bookingId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var tour = await scope.ServiceProvider.GetRequiredService<ITourStore>().GetByBookingId(bookingId, ct)
            ?? throw new InvalidOperationException("The hosted booking was not found.");
        if (tour.UpdateBookingDiscount(bookingId, DiscountType.Percentage, 10m, "Synthetic discount reason").IsFailure
            || tour.CompleteBooking(bookingId).IsFailure)
        {
            throw new InvalidOperationException("The hosted booking could not be completed.");
        }

        await scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>().SaveEntities(ct);
    }

    /// <summary>Completes a booking after giving it staff notes and a discount with a staff-written reason.</summary>
    /// <param name="bookingId">The booking.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task CompleteWithStaffText(Guid bookingId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var tour = await scope.ServiceProvider.GetRequiredService<ITourStore>().GetByBookingId(bookingId, ct)
            ?? throw new InvalidOperationException("The hosted booking was not found.");
        if (tour.UpdateBookingDiscount(bookingId, DiscountType.Percentage, 10m, "Synthetic discount reason").IsFailure
            || tour.CompleteBooking(bookingId).IsFailure
            || tour.UpdateBookingNotes(bookingId, "Synthetic staff note").IsFailure)
        {
            throw new InvalidOperationException("The hosted booking could not be completed.");
        }

        await scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>().SaveEntities(ct);
    }

    /// <summary>Clears the notes of a booking as an ordinary staff edit, outside any erasure.</summary>
    /// <param name="bookingId">The booking.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task ClearNotes(Guid bookingId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var tour = await scope.ServiceProvider.GetRequiredService<ITourStore>().GetByBookingId(bookingId, ct)
            ?? throw new InvalidOperationException("The hosted booking was not found.");
        if (tour.UpdateBookingNotes(bookingId, null).IsFailure)
        {
            throw new InvalidOperationException("The hosted booking notes could not be cleared.");
        }

        await scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>().SaveEntities(ct);
    }

    /// <summary>Reads the discount of a booking after a change.</summary>
    /// <param name="bookingId">The booking.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The discount amount and reason.</returns>
    public async Task<(decimal Amount, string? Reason)> ReadDiscount(Guid bookingId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var tour = await scope.ServiceProvider.GetRequiredService<ITourStore>().GetByBookingId(bookingId, ct)
            ?? throw new InvalidOperationException("The hosted booking was not found.");
        var discount = tour.Bookings.Single(booking => booking.Id == bookingId).Discount;
        return (discount.Amount, discount.Reason);
    }

    /// <summary>Removes the companion from a booking through the booking details command, as an ordinary booking edit does.</summary>
    /// <param name="bookingId">The booking.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The command result.</returns>
    public async Task<Result> RemoveCompanion(Guid bookingId, CancellationToken ct) =>
        await Send(new UpdateBookingDetailsCommand(bookingId, RoomTypeDto.DoubleOccupancy, BikeTypeDto.Regular, null, null), ct);

    /// <summary>Changes the principal traveler's bike and keeps the companion, through the booking details command.</summary>
    /// <param name="bookingId">The booking.</param>
    /// <param name="companionId">The companion that stays on the booking.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The command result.</returns>
    public async Task<Result> ChangePrincipalBike(Guid bookingId, Guid companionId, CancellationToken ct) =>
        await Send(new UpdateBookingDetailsCommand(bookingId, RoomTypeDto.DoubleOccupancy, BikeTypeDto.EBike, companionId, BikeTypeDto.Regular), ct);

    /// <summary>Adds the next revision to a stored document, generated for the given travelers.</summary>
    /// <param name="documentId">Any revision of the document; the new revision replaces it.</param>
    /// <param name="travelerCustomerIds">The travelers of the booking when the revision is generated.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task AddRevision(Guid documentId, IReadOnlyList<Guid> travelerCustomerIds, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
        var document = await store.GetByDocumentId(documentId, ct)
            ?? throw new InvalidOperationException("The hosted document was not found.");
        _ = document.Regenerated(
            documentId,
            TimeProvider.System.GetUtcNow(),
            DocumentInfrastructureTestData.CreateDraft(document.Lineage.SourceId, "3", travelerCustomerIds));
        await store.Save(document, ct);
    }

    /// <summary>Reads a customer and the notes of a booking after a change.</summary>
    /// <param name="customerId">The customer.</param>
    /// <param name="bookingId">The booking.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The customer's first name, anonymization time and the booking notes.</returns>
    public async Task<(string FirstName, DateTimeOffset? AnonymizedAt, string? Notes)> ReadSubject(Guid customerId, Guid bookingId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var customer = await scope.ServiceProvider.GetRequiredService<ICustomerStore>().GetById(customerId, ct)
            ?? throw new InvalidOperationException("The hosted customer was not found.");
        var tour = await scope.ServiceProvider.GetRequiredService<ITourStore>().GetByBookingId(bookingId, ct)
            ?? throw new InvalidOperationException("The hosted booking was not found.");
        return (customer.PersonalInfo.FirstName, customer.AnonymizedAt, tour.Bookings.Single(booking => booking.Id == bookingId).Notes);
    }

    /// <summary>Sends a command in a fresh scope.</summary>
    /// <typeparam name="TResponse">The command response.</typeparam>
    /// <param name="command">The command.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The response.</returns>
    public async Task<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, ct);
    }

    /// <summary>Opens and verifies a case.</summary>
    /// <param name="kind">The request kind.</param>
    /// <param name="customerId">The subject.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The case identifier.</returns>
    public async Task<Guid> OpenVerified(string kind, Guid customerId, CancellationToken ct)
    {
        var caseId = Guid.CreateVersion7();
        var input = new CreateSubjectRequestDto
        {
            Id = caseId,
            Kind = kind,
            SubjectCustomerId = customerId,
            CaseReference = "case-hosted-1",
            ReceivedAt = TimeProvider.System.GetUtcNow().AddDays(-1),
        };
        var opened = await Send(new OpenSubjectRequestCommand(input, "admin-1"), ct);
        var verify = new VerifySubjectIdentityDto { Method = ContractConstants.SubjectVerificationKnownContactChannel, VerificationReference = "evidence-1" };
        var verified = await Send(new VerifySubjectIdentityCommand(caseId, verify, "admin-1"), ct);
        if (opened.IsFailure || verified.IsFailure)
        {
            throw new InvalidOperationException("The hosted case could not be prepared.");
        }

        return caseId;
    }

    /// <summary>Reads a case through the read model.</summary>
    /// <param name="caseId">The case.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The case, or <see langword="null" />.</returns>
    public async Task<GetSubjectRequestDto?> Find(Guid caseId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISubjectRequestQuery>().Find(caseId, ct);
    }

    /// <summary>Lists the cases through the read model.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The cases.</returns>
    public async Task<GetSubjectRequestsDto> List(CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISubjectRequestQuery>().List(ct);
    }

    /// <summary>Locates a subject's records.</summary>
    /// <param name="customerId">The subject.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The inventory.</returns>
    public async Task<SubjectRecordInventory> Locate(Guid customerId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISubjectRecordStore>().Locate(customerId, ct);
    }

    /// <summary>Reads the audit actions of a case in order.</summary>
    /// <param name="caseId">The case.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The actions.</returns>
    public async Task<SubjectRequestAction[]> AuditActions(Guid caseId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        return await context.SubjectRequestAuditRecords.Where(record => record.CaseId == caseId)
            .OrderBy(record => record.OccurredAtUtc).ThenBy(record => record.Id)
            .Select(record => record.Action).ToArrayAsync(ct);
    }

    /// <summary>Reads the disposition history entries as their kind, removed record and lineage.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The entries in the order they occurred.</returns>
    public async Task<(DocumentDispositionKind Kind, Guid TargetId, Guid? LineageId)[]> DispositionEntries(CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var entries = await context.DocumentDispositionEntries.OrderBy(entry => entry.OccurredAt).ThenBy(entry => entry.Id)
            .Select(entry => new { entry.Kind, entry.TargetId, entry.DocumentLineageId }).ToArrayAsync(ct);
        return [.. entries.Select(entry => (entry.Kind, entry.TargetId, entry.DocumentLineageId))];
    }

    /// <summary>Reads the staff members.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The members, active or not.</returns>
    public async Task<StaffMember[]> ReadStaff(CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>().StaffMembers.AsNoTracking().ToArrayAsync(ct);
    }

    /// <summary>Reads whether a hold is released and how many release requests it has.</summary>
    /// <param name="holdId">The hold.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The release state.</returns>
    public async Task<(bool Released, int Requests)> ReadHoldRelease(Guid holdId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var released = await context.Set<Hold>().AnyAsync(hold => hold.Id == holdId && hold.ReleasedAt != null, ct);
        return (released, await context.DocumentHoldReleaseRequests.CountAsync(request => request.HoldId == holdId, ct));
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await _provider.DisposeAsync();
}
