using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.DatabaseInitializer;
using SharedKernel.ServiceDefaults;
using ViajantesTurismo.ServiceDefaults;

if (args is ["report", ..])
{
    return await RunOperatorCommand(args, FinalizedArtifactIntegrityCommand.Run);
}

if (args is [var command, ..] && command is not ['-' or '/', ..] && !command.AsSpan().Contains('='))
{
    await Console.Error.WriteLineAsync("Unknown command. Use report.");
    return 2;
}

return await InitializationProcess.Run(() =>
{
    var builder = Host.CreateApplicationBuilder(args);

    builder.AddApplicationDefaults(ViajantesTurismoServiceDefaults.Configure).AddViajantesTurismoTelemetry();

    builder.AddAdminDatabaseInitialization();
    builder.AddBrandingInfrastructure(addOutboxRelay: false);

    builder.Services.AddSingleton<DatabaseInitializationWorker>();

    return builder.Build();
});

static async Task<int> RunOperatorCommand(
    string[] args, Func<string[], TextWriter, TextWriter, CancellationToken, Task<int>> command)
{
    using var cancellation = new CancellationTokenSource();
    Console.CancelKeyPress += Cancel;
    try
    {
        return await command(args, Console.Out, Console.Error, cancellation.Token);
    }
    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
    {
        return 130;
    }
    finally
    {
        Console.CancelKeyPress -= Cancel;
    }

    void Cancel(object? sender, ConsoleCancelEventArgs eventArgs)
    {
        eventArgs.Cancel = true;
        cancellation.Cancel();
    }
}
