using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.DatabaseInitializer;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.DatabaseInitializer;

/// <summary>The host the database initializer entry point builds, with only the settings a deployment gives that service.</summary>
internal sealed class DatabaseInitializerEntryPoint(IHost host) : IDisposable
{
    /// <summary>
    /// Builds the entry point's host in <paramref name="environmentName"/> with the two connection strings it reads and
    /// <paramref name="settings"/>. It sets no host list, no client address source and no signing key: only the HTTP
    /// services read those.
    /// </summary>
    public static DatabaseInitializerEntryPoint Build(string environmentName, params string[] settings) => new(WorkerTestHost.Build(
        typeof(InitializationProcess).Assembly,
        [
            $"--environment={environmentName}",
            $"--ConnectionStrings:{ResourceNames.AdminDatabase}=Host=localhost;Database=admin;Username=test;Password=test",
            $"--ConnectionStrings:{ResourceNames.CatalogDatabase}=Host=localhost;Database=catalog;Username=test;Password=test",
            .. settings
        ]));

    /// <summary>Runs the options validation the host runs when it starts, without starting its services.</summary>
    public async Task ValidateStartup(CancellationToken ct) => await host.Services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(ct);

    /// <inheritdoc />
    public void Dispose() => host.Dispose();
}
