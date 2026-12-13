using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Serves one projection status and holds reads or actions open until the test releases them.</summary>
internal sealed class GatedBrandingRecoveryApiClient(GetBrandingProjectionRecoveryDto status) : IBrandingProjectionRecoveryApiClient
{
    /// <summary>Gets or sets the gate a status read awaits before it answers.</summary>
    public Task ReadGate { get; set; } = Task.CompletedTask;

    /// <summary>Gets or sets the gate a recovery action awaits before it answers.</summary>
    public Task ActionGate { get; set; } = Task.CompletedTask;

    /// <summary>Gets the number of begin-recovery requests received.</summary>
    public int BeginRequests
    {
        get; private set;
    }

    /// <summary>Gets the number of reseed authorizations received.</summary>
    public int ReseedRequests
    {
        get; private set;
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetBrandingProjectionRecoveryDto>> Read(CancellationToken ct)
    {
        await ReadGate.WaitAsync(ct);
        return HttpOutcomeMapper.Succeeded(System.Net.HttpStatusCode.OK, status);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Begin(CreateBrandingProjectionRecoveryDto request, CancellationToken ct)
    {
        BeginRequests++;
        await ActionGate.WaitAsync(ct);
        return FakeApiClientOutcomes.TransportFailure();
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> AuthorizeReseed(CreateBrandingReseedAuthorizationDto request, CancellationToken ct)
    {
        ReseedRequests++;
        await ActionGate.WaitAsync(ct);
        return FakeApiClientOutcomes.TransportFailure();
    }
}
