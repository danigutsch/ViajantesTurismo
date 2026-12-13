using System.Text.Json;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>In-memory <see cref="IBrandingApiClient"/> fake with switches to simulate failures and bad responses.</summary>
internal sealed class FakeBrandingApiClient : IBrandingApiClient
{
    private BrandingSettingsDto branding = CreateDefaultBranding();

    /// <summary>Holds the public settings response until the test releases it, if set.</summary>
    public Task? ResponseGate
    {
        get; set;
    }

    /// <summary>When true, reads throw <see cref="HttpRequestException"/>.</summary>
    public bool FailRequests
    {
        get; set;
    }

    /// <summary>When true, reads throw <see cref="InvalidOperationException"/> to simulate an empty response.</summary>
    public bool ReturnEmptyResponse
    {
        get; set;
    }

    /// <summary>When true, reads throw <see cref="JsonException"/> to simulate malformed JSON.</summary>
    public bool ReturnMalformedResponse
    {
        get; set;
    }

    /// <summary>When true, reads throw <see cref="NotSupportedException"/> to simulate unsupported content.</summary>
    public bool ReturnUnsupportedResponse
    {
        get; set;
    }

    /// <summary>When true, reads throw <see cref="BrokenCircuitException"/> to simulate an open circuit breaker.</summary>
    public bool OpenCircuit
    {
        get; set;
    }

    /// <summary>When true, reads throw <see cref="TimeoutRejectedException"/> to simulate a resilience timeout.</summary>
    public bool TimeOut
    {
        get; set;
    }

    /// <summary>Replaces the branding returned by later reads.</summary>
    public void SetBranding(BrandingSettingsDto branding)
    {
        ArgumentNullException.ThrowIfNull(branding);
        this.branding = branding;
    }

    /// <summary>Returns the current branding, or throws according to the failure switches.</summary>
    public async Task<BrandingSettingsDto> GetPublicSettings(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (FailRequests)
        {
            throw new HttpRequestException("Branding unavailable.");
        }

        if (ReturnEmptyResponse)
        {
            throw new InvalidOperationException("Branding returned an empty response.");
        }

        ThrowIfResilienceShouldFail();
        ThrowIfBrandingContentShouldFail();
        return ResponseGate is { } gate ? await WaitForResponse(gate, ct) : branding;
    }

    /// <summary>Same as <see cref="GetPublicSettings"/>.</summary>
    public async Task<BrandingSettingsDto> GetSettings(CancellationToken ct)
    {
        return await GetPublicSettings(ct);
    }

    /// <summary>Stores <paramref name="request"/> as the current branding and returns it.</summary>
    public Task<BrandingSettingsDto> SaveSettings(BrandingSettingsDto request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        branding = request;
        return Task.FromResult(request);
    }

    private async Task<BrandingSettingsDto> WaitForResponse(Task gate, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        return branding;
    }

    private void ThrowIfResilienceShouldFail()
    {
        if (OpenCircuit)
        {
            throw new BrokenCircuitException("The Branding circuit is open.");
        }

        if (TimeOut)
        {
            throw new TimeoutRejectedException("Branding did not answer in time.");
        }
    }

    private void ThrowIfBrandingContentShouldFail()
    {
        if (ReturnMalformedResponse)
        {
            throw new JsonException("Branding returned malformed JSON.");
        }

        if (ReturnUnsupportedResponse)
        {
            throw new NotSupportedException("Branding returned unsupported content.");
        }
    }

    private static BrandingSettingsDto CreateDefaultBranding()
    {
        return new BrandingSettingsDto
        {
            BrandName = "Viajantes Turismo",
            LogoUri = string.Empty,
            PrimaryColor = "#0F766E",
            AccentColor = "#F97316",
            BackgroundColor = "#FFFBF5",
            TextColor = "#1F2937",
            HeadingFontFamily = "Georgia",
            BodyFontFamily = "system-ui"
        };
    }
}
