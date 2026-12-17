using SharedKernel.Branding.Projection;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Concurrency;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Branding;

/// <summary>Races the recovery commands of the Branding projection over the real stores on PostgreSQL.</summary>
internal static class BrandingRecoveryRaceScenario
{
    /// <summary>The table that holds the single recovery row.</summary>
    public const string Recovery = "branding_projection.recovery";

    /// <summary>Creates the scenario with the stored projection.</summary>
    public static async Task<CommandRaceScenario> Create(AppHostPostgreSqlFixture fixture, CancellationToken ct) =>
        await CommandRaceScenario.Create(fixture, ct, static services =>
        {
            services.AddBrandingProjectionPersistence();
            services.AddScoped<IBrandingRecoveryActionStore, EfBrandingRecoveryActionStore>();
            services.AddBrandingProjectionRecovery();
            services.AddScoped<BrandingProjectionRecoveryReader>();
        });

    /// <summary>A confirmed request to start the recovery.</summary>
    public static BeginBrandingProjectionRecoveryCommand Begin(Guid requestId, string reason) =>
        new(new CreateBrandingProjectionRecoveryDto { RequestId = requestId, Confirmed = true, Reason = reason }, "ana");

    /// <summary>A confirmed authorization of one reseed of an empty projection.</summary>
    public static AuthorizeBrandingReseedCommand Authorize(Guid eventId) =>
        new(new CreateBrandingReseedAuthorizationDto
        {
            RequestId = Guid.CreateVersion7(),
            Confirmed = true,
            Reason = "Restored after the incident",
            IncidentReference = "INC-42",
            EventId = eventId,
            TargetSourceEpoch = Guid.CreateVersion7(),
            TargetSourceRevision = 1,
        }, "ana");

    /// <summary>Reads the reason of the recovery, the authorized event and how many actions are recorded.</summary>
    public static async Task<(string Reason, Guid? EventId, long Actions)> Read(CommandRaceScenario scenario, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        await using var dataSource = NpgsqlDataSource.Create(scenario.Database.ConnectionString);
        await using var command = dataSource.CreateCommand("""
                                                           SELECT "Reason", "AuthorizedEventId", (SELECT COUNT(*) FROM branding_projection.recovery_actions)
                                                           FROM branding_projection.recovery;
                                                           """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return (reader.GetString(0), await reader.IsDBNullAsync(1, ct) ? null : reader.GetGuid(1), reader.GetInt64(2));
    }
}
