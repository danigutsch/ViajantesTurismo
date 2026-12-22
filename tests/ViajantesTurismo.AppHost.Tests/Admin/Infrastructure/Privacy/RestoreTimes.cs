using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>The instants and clocks of the restore tests, which replay a disposition history over a backup.</summary>
internal static class RestoreTimes
{
    /// <summary>Gets the current instant truncated to whole seconds.</summary>
    public static DateTimeOffset Now() => DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());

    /// <summary>Gets the current instant truncated to whole seconds, plus one second.</summary>
    public static DateTimeOffset OneSecondFromNow() =>
        DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() + 1);

    /// <summary>Creates a clock that stands one minute past the settling period of a watermark recorded at <paramref name="recordedAt"/>.</summary>
    public static FakeTimeProvider SettledAfter(DateTimeOffset recordedAt) =>
        new(recordedAt + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1));
}
