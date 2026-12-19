using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.AuditTrail;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.Domain;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>Builds Admin write context test scopes over in-memory databases.</summary>
internal static class AdminWriteDbContextTestFactory
{
    /// <summary>Builds a scope using the given domain event dispatcher, the outbox and any additional interceptors.</summary>
    public static AdminWriteDbContextTestScope CreateWithDomainEventDispatcher(
        IDomainEventDispatcher dispatcher,
        params IInterceptor[] additionalInterceptors)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);

        var services = new ServiceCollection();
        services.AddSingleton(dispatcher);
        services.AddAdminIntegrationEventContract();
        if (dispatcher is OutboxEnqueuingDomainEventDispatcher enqueuingDispatcher)
        {
            services.AddSingleton(enqueuingDispatcher.TimeProvider);
        }
        services.AddDocumentWorkflowReader<AdminWriteDbContext>(DocumentArtifactBodyStorage.Configure);
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIntegrationEvents<AdminWriteDbContext>().WithOutbox();
        services.AddDbContextPool<AdminWriteDbContext>(
            (provider, options) =>
            {
                options.UseInMemoryDatabase(Guid.NewGuid().ToString("N"));
                services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, enableDevelopmentDiagnostics: false);
                options.AddInterceptors(additionalInterceptors);
                options.UseRecordVersions();
            },
            poolSize: 1);

        var provider = services.BuildServiceProvider();
        try
        {
            return new AdminWriteDbContextTestScope(provider);
        }
        catch
        {
            provider.Dispose();
            throw;
        }
    }

    /// <summary>Builds a validated scope using the generated integration event dispatcher, optionally registering a lifecycle probe handler.</summary>
    public static AdminWriteDbContextTestScope CreateWithGeneratedIntegrationEventDispatcher(
        DomainEventDispatchLifecycleProbe? probe = null,
        params IInterceptor[] additionalInterceptors)
    {
        var services = new ServiceCollection();
        services.AddAdminIntegrationEventContract();
        if (probe is not null)
        {
            services.AddSingleton(probe);
            services.AddScoped<IDomainEventDispatchHandler, AsyncOnlyDomainEventDispatchProbeHandler>();
        }

        services.AddDomainEventProcessing();
        services.AddSingleton<IAuditTrailSink<DocumentAuditRecord>, CapturingDocumentAuditTrailSink>();
        services.AddSaveChangesAuditTrailSink<AdminWriteDbContext, TourRetirementAuditRecord>();
        services.AddSaveChangesAuditTrailSink<AdminWriteDbContext, StaffDirectoryAuditRecord>();
        services.AddSaveChangesAuditTrailSink<AdminWriteDbContext, SubjectRequestAuditRecord>();
        services.AddDocumentWorkflowReader<AdminWriteDbContext>(DocumentArtifactBodyStorage.Configure);
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIntegrationEvents<AdminWriteDbContext>().WithOutbox();
        services.AddDbContextPool<AdminWriteDbContext>(
            (provider, options) =>
            {
                options.UseInMemoryDatabase(Guid.NewGuid().ToString("N"));
                services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, enableDevelopmentDiagnostics: false);
                options.AddInterceptors(additionalInterceptors);
                options.UseRecordVersions();
            },
            poolSize: 1);

        var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
        try
        {
            return new AdminWriteDbContextTestScope(provider);
        }
        catch
        {
            provider.Dispose();
            throw;
        }
    }

    /// <summary>Builds a relational context over a connection string that is never opened, with the Branding projection tables of SharedKernel in its model.</summary>
    public static AdminWriteDbContext CreateWithBrandingProjection(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddBrandingProjectionPersistence();
        using var provider = services.BuildServiceProvider();
        var options = new DbContextOptionsBuilder<AdminWriteDbContext>()
            .UseNpgsql(connectionString)
            // WHY: the model differs from the shared one of the other tests, so it must not come from the cache of the shared service provider.
            .EnableServiceProviderCaching(false)
            .Options;
        return new AdminWriteDbContext(options, provider.GetServices<IDbContextConfiguration<AdminWriteDbContext>>());
    }
}
