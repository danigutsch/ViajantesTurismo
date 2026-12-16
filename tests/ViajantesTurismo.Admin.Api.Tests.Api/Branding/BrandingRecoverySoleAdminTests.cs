using SharedKernel.Branding.Projection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Branding;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class BrandingRecoverySoleAdminTests
{
    [Fact]
    public async Task The_sole_admin_begins_recovery_and_authorizes_the_reseed_that_returns_the_projection_to_ready()
    {
        // Arrange
        await using var scenario = BrandingRecoveryApiScenario.CreateForSoleAdmin();
        var ct = TestContext.Current.CancellationToken;
        var epoch = Guid.CreateVersion7();
        await scenario.Deliver(BrandingRecoveryApiScenario.Revision(epoch, 4), ct);
        var restoredEpoch = Guid.CreateVersion7();
        var reseed = BrandingRecoveryApiScenario.Revision(restoredEpoch, 1, "Restored");
        var begin = new CreateBrandingProjectionRecoveryDto
        {
            RequestId = Guid.CreateVersion7(),
            Confirmed = true,
            Reason = "Branding source restored from backup",
        };

        // Act
        var begun = await scenario.Recovery.Begin(begin, ct);
        var recovering = await scenario.Recovery.Read(ct);
        var watermark = recovering.Value.ShouldNotBeNull();
        var authorize = new CreateBrandingReseedAuthorizationDto
        {
            RequestId = Guid.CreateVersion7(),
            Confirmed = true,
            Reason = "Republish the restored settings",
            IncidentReference = "INC-2026-11-28",
            ExpectedSourceEpoch = watermark.SourceEpoch,
            ExpectedSourceRevision = watermark.SourceRevision,
            EventId = reseed.EventId,
            TargetSourceEpoch = restoredEpoch,
            TargetSourceRevision = 1,
        };
        var authorized = await scenario.Recovery.AuthorizeReseed(authorize, ct);
        var pending = await scenario.Recovery.Read(ct);
        await scenario.Deliver(reseed, ct);
        var ready = await scenario.Recovery.Read(ct);

        // Assert
        begun.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        watermark.IsRecovering.ShouldBeTrue();
        watermark.SourceEpoch.ShouldBe(epoch);
        watermark.SourceRevision.ShouldBe(4);
        authorized.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        pending.Value.ShouldNotBeNull().AuthorizedReseed.ShouldNotBeNull().EventId.ShouldBe(reseed.EventId);
        var final = ready.Value.ShouldNotBeNull();
        final.IsRecovering.ShouldBeFalse();
        final.SourceEpoch.ShouldBe(restoredEpoch);
        final.SourceRevision.ShouldBe(1);
        final.AuthorizedReseed.ShouldBeNull();
        scenario.Actions.Actions.Select(action => action.Kind)
            .ShouldBe([BrandingRecoveryActionKind.Begin, BrandingRecoveryActionKind.AuthorizeReseed]);
        scenario.Actions.Actions.Select(action => action.ActorId).Distinct().ShouldHaveSingleItem()
            .ShouldBe(BrandingRecoveryApiScenario.AdminSubject);
        scenario.Projection.Audit.ShouldHaveSingleItem().Actor.ShouldBe(BrandingRecoveryApiScenario.AdminSubject);
    }

    [Fact]
    public async Task Resending_the_same_confirmed_requests_after_the_reseed_is_safe()
    {
        // Arrange
        await using var scenario = BrandingRecoveryApiScenario.CreateForSoleAdmin();
        var ct = TestContext.Current.CancellationToken;
        var epoch = Guid.CreateVersion7();
        await scenario.Deliver(BrandingRecoveryApiScenario.Revision(epoch, 2), ct);
        var reseed = BrandingRecoveryApiScenario.Revision(epoch, 2);
        var begin = new CreateBrandingProjectionRecoveryDto { RequestId = Guid.CreateVersion7(), Confirmed = true, Reason = "Projection corrupted" };
        var authorize = new CreateBrandingReseedAuthorizationDto
        {
            RequestId = Guid.CreateVersion7(),
            Confirmed = true,
            Reason = "Republish current snapshot",
            IncidentReference = "INC-7",
            ExpectedSourceEpoch = epoch,
            ExpectedSourceRevision = 2,
            EventId = reseed.EventId,
            TargetSourceEpoch = epoch,
            TargetSourceRevision = 2,
        };
        _ = await scenario.Recovery.Begin(begin, ct);
        _ = await scenario.Recovery.AuthorizeReseed(authorize, ct);
        await scenario.Deliver(reseed, ct);

        // Act
        var beginAgain = await scenario.Recovery.Begin(begin, ct);
        var authorizeAgain = await scenario.Recovery.AuthorizeReseed(authorize, ct);
        var status = await scenario.Recovery.Read(ct);

        // Assert
        beginAgain.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        authorizeAgain.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        status.Value.ShouldNotBeNull().IsRecovering.ShouldBeFalse();
        scenario.Actions.Actions.Count.ShouldBe(2);
        scenario.Projection.Audit.ShouldHaveSingleItem().Kind.ShouldBe(BrandingRecoveryAuditKind.SameEpochReseed);
    }

    [Fact]
    public async Task Refusals_return_typed_outcomes_and_record_no_audit()
    {
        // Arrange
        await using var scenario = BrandingRecoveryApiScenario.CreateForSoleAdmin();
        var ct = TestContext.Current.CancellationToken;
        var requestId = Guid.CreateVersion7();
        var notRecovering = new CreateBrandingReseedAuthorizationDto
        {
            RequestId = Guid.CreateVersion7(),
            Confirmed = true,
            Reason = "Republish",
            IncidentReference = "INC-8",
            EventId = Guid.CreateVersion7(),
            TargetSourceEpoch = Guid.CreateVersion7(),
            TargetSourceRevision = 1,
        };
        var unconfirmed = new CreateBrandingProjectionRecoveryDto { RequestId = requestId, Confirmed = false, Reason = "Projection lost" };

        // Act
        var conflict = await scenario.Recovery.AuthorizeReseed(notRecovering, ct);
        var invalid = await scenario.Recovery.Begin(unconfirmed, ct);

        // Assert
        conflict.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        invalid.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        scenario.Actions.Actions.ShouldBeEmpty();
        scenario.Projection.Recovery.ShouldBeNull();
    }

    [Theory]
    [InlineData("api/v1/operations/branding-recovery/begin")]
    [InlineData("api/v1/operations/branding-recovery/reseed-authorization")]
    public async Task Recovery_mutations_require_the_admin_recovery_permission_and_the_mutation_rate_limit(string route)
    {
        // Arrange
        await using var scenario = BrandingRecoveryApiScenario.CreateForSoleAdmin();

        // Act
        var endpoint = scenario.Routes
            .Where(item => string.Equals(item.RoutePattern.RawText?.TrimStart('/'), route, StringComparison.Ordinal))
            .ShouldHaveSingleItem();
        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(metadata => metadata.Policy).ToArray();
        var rateLimit = endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>();

        // Assert
        policies.ShouldContain(AdminAuthorization.BrandingRecovery);
        rateLimit.ShouldNotBeNull().PolicyName.ShouldBe(AdminSecurityBaseline.MutationRateLimitPolicy);
    }
}
