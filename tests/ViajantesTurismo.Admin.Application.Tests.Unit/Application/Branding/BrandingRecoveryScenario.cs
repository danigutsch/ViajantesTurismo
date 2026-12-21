using SharedKernel.Branding.Projection;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Branding;

/// <summary>The branding recovery handlers over in-memory stores, in a named starting state.</summary>
internal sealed class BrandingRecoveryScenario
{
    private BrandingRecoveryScenario()
    {
        BeginHandler = BrandingRecoveryCommandTestData.BeginHandler(Projection, Actions);
        AuthorizeHandler = BrandingRecoveryCommandTestData.AuthorizeHandler(Projection, Actions);
        Applier = new BrandingProjectionApplier(Projection, new FakeTimeProvider(BrandingRecoveryCommandTestData.Now));
    }

    /// <summary>Gets the branding projection store.</summary>
    public FakeBrandingProjectionStore Projection { get; } = new();

    /// <summary>Gets the recorded Admin recovery actions.</summary>
    public FakeBrandingRecoveryActionStore Actions { get; } = new();

    /// <summary>Gets the handler that begins a recovery.</summary>
    public BeginBrandingProjectionRecoveryCommandHandler BeginHandler
    {
        get;
    }

    /// <summary>Gets the handler that authorizes a reseed.</summary>
    public AuthorizeBrandingReseedCommandHandler AuthorizeHandler
    {
        get;
    }

    /// <summary>Gets the applier that the worker uses on the same projection.</summary>
    public BrandingProjectionApplier Applier
    {
        get;
    }

    /// <summary>Creates an empty projection that is not recovering.</summary>
    public static BrandingRecoveryScenario Empty() => new();

    /// <summary>Creates a projection that has applied the source revision.</summary>
    public static async Task<BrandingRecoveryScenario> Applied(long revision)
    {
        var scenario = Empty();
        await scenario.Applier.Apply(BrandingProjectionTestData.CreateEvent(revision), TestContext.Current.CancellationToken);
        return scenario;
    }

    /// <summary>Creates an empty projection for which the Admin has begun a recovery.</summary>
    public static async Task<BrandingRecoveryScenario> Recovering() => await Begin(Empty());

    /// <summary>Creates a projection at the source revision for which the Admin has begun a recovery.</summary>
    public static async Task<BrandingRecoveryScenario> RecoveringFrom(long revision) => await Begin(await Applied(revision));

    private static async Task<BrandingRecoveryScenario> Begin(BrandingRecoveryScenario scenario)
    {
        var begun = await scenario.BeginHandler.Handle(BrandingRecoveryCommandTestData.Begin(), TestContext.Current.CancellationToken);
        return begun.IsSuccess ? scenario : throw new InvalidOperationException("The recovery did not begin.");
    }
}
