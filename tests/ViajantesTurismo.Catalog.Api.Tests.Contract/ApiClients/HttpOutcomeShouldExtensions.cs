using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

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

    /// <summary>Verifies the kind and that a value came back exactly when the call succeeded.</summary>
    public static void ShouldHaveKindAndValueOnlyWhenSucceeded<T>(this HttpOutcome<T> outcome, HttpOutcomeKind kind)
        where T : class
    {
        outcome.Kind.ShouldBe(kind);
        var hasValue = outcome.Value is not null;
        hasValue.ShouldBe(kind == HttpOutcomeKind.Succeeded);
    }

    /// <summary>Verifies the kind of failure, the status it came from and that no value came back.</summary>
    public static void ShouldFail<T>(this HttpOutcome<T> outcome, HttpOutcomeKind kind, HttpStatusCode status)
        where T : class
    {
        outcome.StatusCode.ShouldBe(status);
        outcome.ShouldHaveNoValue(kind);
    }
}
