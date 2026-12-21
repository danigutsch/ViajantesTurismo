namespace ViajantesTurismo.Admin.Application.Tests.Context;

/// <summary>Named failure expectations on domain results. Each returns what a step may check further.</summary>
public static class ResultShouldExtensions
{
    /// <summary>Verifies that the operation ran and failed.</summary>
    public static ResultError ShouldHaveFailed(this Result? actual) => actual.ShouldNotBeNull().ShouldHaveFailed();

    /// <summary>Verifies that the operation ran and failed.</summary>
    public static ResultError ShouldHaveFailed<T>(this Result<T>? actual) where T : notnull => actual.ShouldNotBeNull().ShouldHaveFailed();

    /// <summary>Verifies that the operation failed.</summary>
    public static ResultError ShouldHaveFailed(this Result actual)
    {
        actual.IsFailure.ShouldBeTrue("Expected failure but got success");
        return actual.ErrorDetails.ShouldNotBeNull();
    }

    /// <summary>Verifies that the operation failed.</summary>
    public static ResultError ShouldHaveFailed<T>(this Result<T> actual)
        where T : notnull
    {
        actual.IsFailure.ShouldBeTrue("Expected failure but got success");
        return actual.ErrorDetails.ShouldNotBeNull();
    }

    /// <summary>Verifies that one validation message, under any field, is exactly <paramref name="message"/>.</summary>
    public static void ShouldReport(this ResultError actual, string message) => actual.ValidationMessages().ShouldContain(message);

    /// <summary>Verifies that the detail or a validation message contains <paramref name="text"/>.</summary>
    public static void ShouldMention(this ResultError actual, string text)
    {
        ArgumentNullException.ThrowIfNull(actual);
        var found = actual.Detail.Contains(text, StringComparison.Ordinal)
            || actual.ValidationMessages().Any(message => message.Contains(text, StringComparison.Ordinal));
        found.ShouldBeTrue($"Expected message '{text}' not found in error details or validation errors.");
    }

    /// <summary>Verifies that the validation messages together contain every word, ignoring case.</summary>
    public static void ShouldMentionInValidation(this ResultError actual, params string[] words)
    {
        ArgumentNullException.ThrowIfNull(words);
        var messages = string.Join(" ", actual.ValidationMessages());
        foreach (var word in words)
        {
            messages.ShouldContain(word, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Verifies a validation error for exactly <paramref name="field"/> and returns its messages.</summary>
    public static IReadOnlyList<string> ShouldHaveInvalidField(this ResultError actual, string field)
    {
        ArgumentNullException.ThrowIfNull(actual);
        var errors = actual.ValidationErrors.ShouldNotBeNull();
        errors.ContainsKey(field).ShouldBeTrue($"Expected validation error for field '{field}' but found: {string.Join(", ", errors.Keys)}");
        return [.. errors[field]];
    }

    /// <summary>Verifies a validation error for the field a sentence names, such as "first name", and returns its messages.</summary>
    public static IReadOnlyList<string> ShouldHaveInvalidNamedField(this ResultError actual, string spokenField)
    {
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentException.ThrowIfNullOrWhiteSpace(spokenField);
        var field = spokenField.Replace(" ", "", StringComparison.Ordinal);
        var matches = actual.ValidationErrors.ShouldNotBeNull()
            .Where(error => error.Key.Equals(field, StringComparison.OrdinalIgnoreCase))
            .ToList();
        (matches.Count > 0).ShouldBeTrue($"Expected validation error for {field}");
        return [.. matches.SelectMany(error => error.Value)];
    }

    /// <summary>Verifies that a field message states the <paramref name="maxLength"/> limit.</summary>
    public static void ShouldStateLimit(this IReadOnlyList<string> actual, int maxLength) =>
        actual.ShouldContain(message => message.Contains(maxLength.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));

    private static IEnumerable<string> ValidationMessages(this ResultError actual)
    {
        ArgumentNullException.ThrowIfNull(actual);
        return actual.ValidationErrors?.Values.SelectMany(messages => messages) ?? [];
    }
}
