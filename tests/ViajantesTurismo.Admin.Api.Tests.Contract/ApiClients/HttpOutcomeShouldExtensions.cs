using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>Assertions about what an API client reports.</summary>
internal static class HttpOutcomeShouldExtensions
{
    /// <summary>Verifies that the call succeeded and returns its value.</summary>
    public static T ShouldSucceed<T>(this HttpOutcome<T> outcome)
        where T : class
    {
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        return outcome.Value.ShouldNotBeNull();
    }

    /// <summary>Verifies the kind of failure and that no value came back.</summary>
    public static void ShouldHaveNoValue<T>(this HttpOutcome<T> outcome, HttpOutcomeKind kind)
        where T : class
    {
        outcome.Kind.ShouldBe(kind);
        outcome.Value.ShouldBeNull();
    }

    /// <summary>Verifies the kind of failure, the status it came from and that no value came back.</summary>
    public static void ShouldFail<T>(this HttpOutcome<T> outcome, HttpOutcomeKind kind, HttpStatusCode status)
        where T : class
    {
        outcome.StatusCode.ShouldBe(status);
        outcome.ShouldHaveNoValue(kind);
    }

    /// <summary>Verifies that a command was refused with the kind of failure and the status it came from.</summary>
    public static void ShouldBeRefused(this HttpOutcome outcome, HttpOutcomeKind kind, HttpStatusCode status)
    {
        outcome.Kind.ShouldBe(kind);
        outcome.StatusCode.ShouldBe(status);
    }

    /// <summary>Verifies that a create succeeded with 201 Created and the location of the new record.</summary>
    /// <param name="outcome">The outcome of the create.</param>
    /// <param name="location">The expected location, or <see langword="null" /> when the response names none.</param>
    public static void ShouldBeCreated(this HttpOutcome outcome, Uri? location)
    {
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.StatusCode.ShouldBe(HttpStatusCode.Created);
        outcome.Location.ShouldBe(location);
    }

    /// <summary>Verifies that a command was refused as a validation problem that names one message for one field.</summary>
    public static void ShouldBeValidationProblem(this HttpOutcome outcome, string field, string message)
    {
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        outcome.ValidationErrors.ShouldNotBeNull()[field].ShouldHaveSingleItem().ShouldBe(message);
    }

    /// <summary>Verifies that a repeated create is a conflict that locates the existing record and returns it.</summary>
    /// <param name="outcome">The outcome of the repeated create.</param>
    /// <param name="location">The expected location of the existing record.</param>
    /// <returns>The existing record.</returns>
    public static T ShouldBeConflictWithExisting<T>(this HttpOutcome<T> outcome, Uri location)
        where T : class
    {
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBe(location);
        return outcome.Value.ShouldNotBeNull();
    }

    /// <summary>Verifies that a repeated create is a conflict that neither locates nor returns an existing record.</summary>
    public static void ShouldBeConflictWithoutExisting<T>(this HttpOutcome<T> outcome)
    {
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBeNull();
        outcome.Value.ShouldBeNull();
    }

    /// <summary>Verifies that a command was refused as a validation problem that names one message for one field.</summary>
    public static void ShouldBeValidationProblem<T>(this HttpOutcome<T> outcome, string field, string message)
    {
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        outcome.ValidationErrors.ShouldNotBeNull()[field].ShouldHaveSingleItem().ShouldBe(message);
    }
}
