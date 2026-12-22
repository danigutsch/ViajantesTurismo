using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Assertions on the outcome of an upload sent through a <see cref="MediaIntakeScenario"/>.</summary>
internal static class MediaIntakeShouldExtensions
{
    /// <summary>Asserts that the upload left no object, announcement or replaced image behind.</summary>
    internal static void ShouldHaveStoredNothing(this MediaIntakeScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        scenario.ObjectStore.ObjectKeys.ShouldBeEmpty();
        scenario.Outbox.Enqueued.ShouldBeEmpty();
        scenario.Images.Current.Id.ShouldBe(scenario.Original.Id);
    }

    /// <summary>Asserts that the result failed and names exactly the messages under the validation field.</summary>
    internal static void ShouldBeRejectedWith<T>(this Result<T> result, string field, params string[] messages)
        where T : notnull
    {
        result.IsFailure.ShouldBeTrue();
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors[field].ShouldBe(messages);
    }

    /// <summary>Asserts that the result failed because the scanner could not give a verdict.</summary>
    internal static void ShouldBeScannerUnavailable<T>(this Result<T> result)
        where T : notnull
    {
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Media upload scanner is unavailable.");
    }
}
