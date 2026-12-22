using ViajantesTurismo.Admin.Application.Import;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

/// <summary>Named expectations about the outcome of a customer import.</summary>
internal static class ImportResultAssertions
{
    /// <summary>Asserts the number of imported rows and of rows with errors.</summary>
    public static void ShouldHaveCounts(this ImportResult result, int successes, int errors)
    {
        result.SuccessCount.ShouldBe(successes);
        result.ErrorCount.ShouldBe(errors);
    }

    /// <summary>Asserts the number of imported rows and of rows with errors.</summary>
    public static void ShouldHaveCounts(this ImportResultDto result, int successes, int errors)
    {
        result.SuccessCount.ShouldBe(successes);
        result.ErrorCount.ShouldBe(errors);
    }

    /// <summary>Asserts the counts and that the listed success rows and error rows are as many as the counts say.</summary>
    public static void ShouldListAsManyRowsAsItCounts(this ImportResultDto result, int successes, int errors)
    {
        result.ShouldHaveCounts(successes, errors);
        (result.SuccessRows?.Count ?? 0).ShouldBe(successes);
        (result.ErrorRows?.Count ?? 0).ShouldBe(errors);
    }

    /// <summary>Asserts that exactly one row error is reported, with these values.</summary>
    public static void ShouldReportOnly(this ImportResultDto result, int line, string field, string message, string email)
    {
        var error = result.ErrorRows.ShouldNotBeNull().ShouldHaveSingleItem();
        error.LineNumber.ShouldBe(line);
        error.Field.ShouldBe(field);
        error.Message.ShouldBe(message);
        error.Email.ShouldBe(email);
    }

    /// <summary>Asserts that nothing was imported and the only conflict is for the email.</summary>
    public static void ShouldReportOnlyAConflictFor(this ImportResultDto result, string email)
    {
        result.SuccessCount.ShouldBe(0);
        result.SuccessRows.ShouldBeNull();
        result.Conflicts.ShouldNotBeNull();
        result.Conflicts.ShouldHaveSingleItem(conflict => conflict.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
    }
}
