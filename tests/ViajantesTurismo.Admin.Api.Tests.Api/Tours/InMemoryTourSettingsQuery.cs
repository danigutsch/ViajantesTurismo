using ViajantesTurismo.Admin.Application.Tours.Settings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Tours;

/// <summary>Reads the in-memory tour settings the same way the read context does.</summary>
internal sealed class InMemoryTourSettingsQuery(InMemoryTourSettingsStore store) : ITourSettingsQuery
{
    /// <inheritdoc />
    public Task<GetTourSettingsDto> Read(CancellationToken ct) =>
        Task.FromResult(new GetTourSettingsDto { DefaultCurrency = (store.Stored?.DefaultCurrency ?? TourSettings.InitialDefaultCurrency).Code });
}
