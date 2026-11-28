using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.ApiServiceTests.Privacy;

/// <summary>The in-memory services behind one data-subject request test host.</summary>
internal sealed class SubjectRequestTestServices
{
    /// <summary>Gets the customers.</summary>
    public FakeCustomerStore Customers { get; } = new();

    /// <summary>Gets the cases.</summary>
    public InMemorySubjectRequestCaseStore Cases { get; } = new();

    /// <summary>Gets the subject records.</summary>
    public InMemorySubjectRecordStore Records { get; } = new();

    /// <summary>Gets the staff directory.</summary>
    public InMemoryStaffDirectoryStore Staff { get; } = new();

    /// <summary>Gets the holds.</summary>
    public InMemoryDispositionHoldStore Holds { get; } = new();

    /// <summary>Gets the hold guard.</summary>
    public FakeDispositionHoldGuard Guard { get; } = new();

    /// <summary>Creates an Admin API host over these services.</summary>
    public WebApplicationFactory<AdminApiHostEntryPoint> CreateHost() =>
        AdminApiTestHost.Create(services =>
        {
            services.Replace(ServiceDescriptor.Scoped<ICustomerStore>(_ => Customers));
            services.Replace(ServiceDescriptor.Scoped<ISubjectRequestCaseStore>(_ => Cases));
            services.Replace(ServiceDescriptor.Scoped<ISubjectRecordStore>(_ => Records));
            services.Replace(ServiceDescriptor.Scoped<ISubjectRequestQuery>(_ => new InMemorySubjectRequestQuery(Cases)));
            services.Replace(ServiceDescriptor.Scoped<IStaffDirectoryStore>(_ => Staff));
            services.RemoveAll<IDispositionHoldStore>();
            services.AddSingleton<IDispositionHoldStore>(Holds);
            services.RemoveAll<IDispositionHoldGuard>();
            services.AddSingleton<IDispositionHoldGuard>(Guard);
            services.Replace(ServiceDescriptor.Scoped<IUnitOfWork, FakeUnitOfWork>());
        });
}
