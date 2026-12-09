using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.MigrationService;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.UnitTests.MigrationService;

/// <summary>The host the migration service entry point builds, with only the settings a deployment gives that service.</summary>
internal sealed class MigrationEntryPoint(IHost host) : IDisposable
{
    /// <summary>Gets the validated owner of schema changes.</summary>
    public SchemaChangeOwner Owner => host.Services.GetRequiredService<IOptions<SchemaChangeOptions>>().Value.Owner;

    /// <summary>
    /// Builds the entry point's host in <paramref name="environmentName"/> with the three connection strings and
    /// <paramref name="settings"/>. It sets no host list, no client address source and no signing key: only the HTTP
    /// services read those.
    /// </summary>
    public static MigrationEntryPoint Build(string environmentName, params string[] settings) => new(WorkerTestHost.Build(
        typeof(MigrationProcess).Assembly,
        [
            $"--environment={environmentName}",
            $"--ConnectionStrings:{ResourceNames.AdminDatabase}=Host=localhost;Database=admin;Username=test;Password=test",
            $"--ConnectionStrings:{ResourceNames.CatalogDatabase}=Host=localhost;Database=catalog;Username=test;Password=test",
            $"--ConnectionStrings:{ResourceNames.SecurityDatabase}=Host=localhost;Database=security;Username=test;Password=test",
            .. settings
        ]));

    /// <summary>Runs the options validation the host runs when it starts, without starting its services.</summary>
    public async Task ValidateStartup(CancellationToken ct) => await host.Services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(ct);

    /// <inheritdoc />
    public void Dispose() => host.Dispose();
}
