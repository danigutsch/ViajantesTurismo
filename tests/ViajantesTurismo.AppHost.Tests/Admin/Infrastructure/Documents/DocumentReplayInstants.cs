using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Names the instants that backup and disposition replay tests derive from the wall clock.</summary>
internal static class DocumentReplayInstants
{
    /// <summary>Gets the current wall-clock time cut to whole seconds, moved by <paramref name="offset" /> before the cut.</summary>
    public static DateTimeOffset WholeSecondsNow(TimeSpan offset = default) =>
        DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().Add(offset).ToUnixTimeSeconds());

    /// <summary>Creates the clock of a recovery run that starts a minute after the watermark settling period behind <paramref name="watermarkedAt" />.</summary>
    public static FakeTimeProvider RecoveryClockAfter(DateTimeOffset watermarkedAt) =>
        new(watermarkedAt + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1));
}
