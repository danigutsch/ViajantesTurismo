using SharedKernel.BuildingBlocks;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Verifies the bounded outcomes and tags of the media accessibility review metrics.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(TestTraitNames.CapabilityName, TestTraits.AiAccessibilityCapability)]
public sealed class MediaAccessibilityTelemetryTests
{
    private const string Outcome = "catalog.outcome";

    private const string Language = "catalog.media_accessibility.language";

    [Theory]
    [InlineData("approved")]
    [InlineData("edited")]
    [InlineData("rejected")]
    [InlineData("failed")]
    [InlineData("missing_alt")]
    public void A_review_decision_is_counted_once_with_its_outcome_and_language(string outcome)
    {
        // Arrange
        using var recorder = new MediaAccessibilityMetricsRecorder();

        // Act
        MediaAccessibilityTelemetry.RecordReview(outcome, PublicContentCultures.PortugueseBrazil);

        // Assert
        var decision = recorder.Measurements.ShouldHaveSingleItem();
        decision.Instrument.ShouldBe("review.decisions");
        decision.Value.ShouldBe(1);
        decision.Tags[Outcome].ShouldBe(outcome);
        decision.Tags[Language].ShouldBe(PublicContentCultures.PortugueseBrazil.Value);
    }

    [Fact]
    public void A_review_decision_with_a_known_queue_age_also_records_that_age()
    {
        // Arrange
        using var recorder = new MediaAccessibilityMetricsRecorder();

        // Act
        MediaAccessibilityTelemetry.RecordReview("approved", PublicContentCultures.EnglishUnitedStates, 12.5);

        // Assert
        var measurements = recorder.Measurements;
        measurements.Count.ShouldBe(2);
        measurements[0].Instrument.ShouldBe("review.decisions");
        measurements[1].Instrument.ShouldBe("review.queue_age");
        measurements[1].Value.ShouldBe(12.5);
        measurements[1].Tags[Outcome].ShouldBe("approved");
        measurements[1].Tags[Language].ShouldBe(PublicContentCultures.EnglishUnitedStates.Value);
    }

    [Fact]
    public void A_review_decision_without_a_supported_language_is_tagged_as_undetermined()
    {
        // Arrange
        using var recorder = new MediaAccessibilityMetricsRecorder();
        ContentCulture? language = null;

        // Act
        MediaAccessibilityTelemetry.RecordReview("rejected", language);

        // Assert
        var decision = recorder.Measurements.ShouldHaveSingleItem();
        decision.Tags[Language].ShouldBe("und");
    }

    [Fact]
    public void An_unknown_review_outcome_is_refused_and_not_counted()
    {
        // Arrange
        using var recorder = new MediaAccessibilityMetricsRecorder();
        Action record = () => MediaAccessibilityTelemetry.RecordReview("private reviewer note", PublicContentCultures.EnglishUnitedStates);

        // Act
        var refused = record.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        refused.ParamName.ShouldBe("outcome");
        recorder.Measurements.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(-0.001)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void A_negative_or_non_finite_queue_age_is_refused_and_not_counted(double queueAgeSeconds)
    {
        // Arrange
        using var recorder = new MediaAccessibilityMetricsRecorder();
        Action record = () => MediaAccessibilityTelemetry.RecordReview("approved", PublicContentCultures.EnglishUnitedStates, queueAgeSeconds);

        // Act
        var refused = record.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        refused.ParamName.ShouldBe("queueAgeSeconds");
        recorder.Measurements.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, "pass")]
    [InlineData(false, "fail")]
    public void An_evaluation_case_is_counted_as_passed_or_failed(bool passed, string expectedOutcome)
    {
        // Arrange
        using var recorder = new MediaAccessibilityMetricsRecorder();

        // Act
        MediaAccessibilityTelemetry.RecordEvaluation(passed);

        // Assert
        var evaluation = recorder.Measurements.ShouldHaveSingleItem();
        evaluation.Instrument.ShouldBe("evaluation.cases");
        evaluation.Value.ShouldBe(1);
        evaluation.Tags[Outcome].ShouldBe(expectedOutcome);
    }

    [Theory]
    [InlineData(true, "missing_alt")]
    [InlineData(false, "unreviewed")]
    public void A_blocked_publication_is_counted_with_the_reason_it_was_blocked(bool missingAltText, string expectedOutcome)
    {
        // Arrange
        using var recorder = new MediaAccessibilityMetricsRecorder();

        // Act
        MediaAccessibilityTelemetry.RecordPublicationBlocker(missingAltText);

        // Assert
        var blocker = recorder.Measurements.ShouldHaveSingleItem();
        blocker.Instrument.ShouldBe("publication.blocked");
        blocker.Value.ShouldBe(1);
        blocker.Tags[Outcome].ShouldBe(expectedOutcome);
    }
}
