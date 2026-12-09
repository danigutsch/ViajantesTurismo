using System.Globalization;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Covers the release-instant filter of the hold overview query.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentHoldOverviewQueryParserTests
{
    [Fact]
    public void A_round_trip_release_instant_filters_the_overview_from_that_instant()
    {
        // Arrange
        var releasedSince = new DateTimeOffset(2026, 11, 30, 9, 15, 0, TimeSpan.FromHours(-3));

        // Act
        var parsed = DocumentHoldOverviewQueryParser.Parse(
            null, null, releasedSince.ToString("O", CultureInfo.InvariantCulture), null, null);

        // Assert
        parsed.Status.ShouldBe(ResultStatus.Ok);
        parsed.Value.ReleasedSince.ShouldBe(releasedSince);
        parsed.Value.State.ShouldBeNull();
        parsed.Value.DocumentId.ShouldBeNull();
    }

    [Theory]
    [InlineData("2026-11-30")]
    [InlineData("30/11/2026 09:15")]
    [InlineData("yesterday")]
    public void A_release_instant_that_is_not_round_trip_text_is_refused(string releasedSince)
    {
        // Act
        var parsed = DocumentHoldOverviewQueryParser.Parse(null, null, releasedSince, null, null);

        // Assert
        parsed.Status.ShouldBe(ResultStatus.Invalid);
    }
}
