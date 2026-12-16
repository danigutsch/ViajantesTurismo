using SharedKernel.Branding.Projection;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Branding;

/// <summary>Builds Admin recovery commands and handlers for one Admin subject over in-memory stores.</summary>
internal static class BrandingRecoveryCommandTestData
{
    /// <summary>The authenticated subject of the sole Admin.</summary>
    public const string AdminSubject = "admin-subject-1";

    /// <summary>The instant the fake clock reports.</summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Creates a begin command with a confirmed default reason.</summary>
    public static BeginBrandingProjectionRecoveryCommand Begin(
        Guid? requestId = null,
        string? reason = "Projection lost after restore",
        bool confirmed = true,
        string actorId = AdminSubject) =>
        new(new CreateBrandingProjectionRecoveryDto
        {
            RequestId = requestId ?? Guid.CreateVersion7(),
            Confirmed = confirmed,
            Reason = reason,
        }, actorId);

    /// <summary>Creates a confirmed reseed authorization for the reseed event and the expected watermark.</summary>
    public static AuthorizeBrandingReseedCommand Authorize(
        Guid? expectedEpoch,
        long? expectedRevision,
        Guid eventId,
        Guid targetEpoch,
        long targetRevision,
        Guid? requestId = null,
        string? reason = "Restore after incident",
        string? incidentReference = "INC-42",
        bool confirmed = true,
        string actorId = AdminSubject) =>
        new(new CreateBrandingReseedAuthorizationDto
        {
            RequestId = requestId ?? Guid.CreateVersion7(),
            Confirmed = confirmed,
            Reason = reason,
            IncidentReference = incidentReference,
            ExpectedSourceEpoch = expectedEpoch,
            ExpectedSourceRevision = expectedRevision,
            EventId = eventId,
            TargetSourceEpoch = targetEpoch,
            TargetSourceRevision = targetRevision,
        }, actorId);

    /// <summary>Creates the begin handler over the stores.</summary>
    public static BeginBrandingProjectionRecoveryCommandHandler BeginHandler(
        FakeBrandingProjectionStore projection,
        FakeBrandingRecoveryActionStore actions) =>
        new(new BrandingProjectionRecoveryService(projection, new FakeTimeProvider(Now)), actions, new FakeTimeProvider(Now));

    /// <summary>Creates the reseed authorization handler over the stores.</summary>
    public static AuthorizeBrandingReseedCommandHandler AuthorizeHandler(
        FakeBrandingProjectionStore projection,
        FakeBrandingRecoveryActionStore actions) =>
        new(new BrandingProjectionRecoveryService(projection, new FakeTimeProvider(Now)), actions, new FakeTimeProvider(Now));
}
