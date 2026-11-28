using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharedKernel.AuditTrail;
using SharedKernel.DispositionHold;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Idempotency.EntityFrameworkCore;
using SharedKernel.Mediator;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Customers;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Staff;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using ViajantesTurismo.HostedTests.Admin.Infrastructure.Payments;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.HostedTests.Admin.Infrastructure.Privacy;

/// <summary>Runs data-subject request commands through the real mediator, transaction, hold guard and stores on PostgreSQL.</summary>
internal sealed class SubjectRequestPostgreSqlSession : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    private SubjectRequestPostgreSqlSession(ServiceProvider provider) => _provider = provider;

    /// <summary>Builds a session over a migrated database.</summary>
    /// <param name="connectionString">The database connection string.</param>
    /// <returns>The session.</returns>
    public static SubjectRequestPostgreSqlSession Create(string connectionString)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.AddApplication();
        var services = builder.Services;
        services.AddMediator();
        services.AddSingleton<ViajantesTurismo.Admin.Application.Branding.IBrandingProjectionStore, PaymentTestBrandingProjection>();
        services.AddSingleton(TimeProvider.System);
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIdempotencyStore<AdminWriteDbContext>();
        services.AddAdminDispositionHolds();
        services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        services.AddPostgreSqlIntegrationEventTransportProducer<AdminWriteDbContext>(IntegrationEventConsumerNames.Catalog);
        services.AddDbContext<AdminWriteDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
            services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, enableDevelopmentDiagnostics: false);
        });
        services.AddScoped<DbContext>(provider => provider.GetRequiredService<AdminWriteDbContext>());
        services.AddDbContext<AdminReadDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .EnableServiceProviderCaching(false));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AdminWriteDbContext>());
        services.AddScoped<IReadCommittedTransaction>(provider => provider.GetRequiredService<AdminWriteDbContext>());
        services.AddTourPersistence();
        services.AddScoped<ICustomerStore, CustomerStore>();
        services.AddScoped<IStaffDirectoryStore, StaffDirectoryStore>();
        services.AddSingleton<IAuditTrailSink<StaffDirectoryAuditRecord>, StaffDirectoryAuditTrailSink>();
        services.AddScoped<ISubjectRequestCaseStore, SubjectRequestCaseStore>();
        services.AddScoped<ISubjectRecordStore, SubjectRecordStore>();
        services.AddScoped<ISubjectRequestQuery, SubjectRequestQuery>();
        services.AddSingleton<IAuditTrailSink<SubjectRequestAuditRecord>, SubjectRequestAuditTrailSink>();
        services.AddSingleton<IAuditTrailSink<DocumentAuditRecord>, DocumentAuditTrailSink>();
        services.AddSingleton<IAuditTrailSink<TourRetirementAuditRecord>, TourRetirementAuditTrailSink>();
        return new SubjectRequestPostgreSqlSession(services.BuildServiceProvider());
    }

    /// <summary>Stores a lineage.</summary>
    /// <param name="lineage">The lineage.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task Seed(DocumentLineage lineage, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        context.DocumentLineages.Add(lineage);
        await context.SaveEntities(ct);
    }

    /// <summary>Places a hold on a lineage through the real hold store.</summary>
    /// <param name="lineageId">The lineage.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task PlaceHold(Guid lineageId, CancellationToken ct)
    {
        await using var scope = _provider.CreateAsyncScope();
        var now = TimeProvider.System.GetUtcNow();
        var hold = Hold.Place(
            ViajantesTurismo.Admin.Application.Documents.Holds.DocumentHoldScopes.ForLineage(lineageId),
            HoldBasis.LegalClaim, "purpose-1", "authority-1", "admin-1", now, now, now.AddDays(30));
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync(global::System.Data.IsolationLevel.ReadCommitted, ct);
        await scope.ServiceProvider.GetRequiredService<IDispositionHoldStore>().Add(hold, ct);
        await context.SaveEntities(ct);
        await transaction.CommitAsync(ct);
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

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
