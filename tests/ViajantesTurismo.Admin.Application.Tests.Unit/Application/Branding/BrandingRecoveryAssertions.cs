using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Branding;

/// <summary>Named expectations about a refused reseed authorization.</summary>
internal static class BrandingRecoveryAssertions
{
    /// <summary>Asserts that the projection is still recovering and has no authorized reseed.</summary>
    public static void ShouldAwaitAuthorization(this FakeBrandingProjectionStore projection) =>
        projection.Recovery.ShouldNotBeNull().Authorization.ShouldBeNull();

    /// <summary>Asserts that beginning the recovery is the only recorded action.</summary>
    public static void ShouldHoldOnlyTheBegin(this FakeBrandingRecoveryActionStore actions) =>
        actions.Actions.ShouldHaveSingleItem().Kind.ShouldBe(BrandingRecoveryActionKind.Begin);
}
