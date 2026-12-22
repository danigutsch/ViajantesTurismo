namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api;

/// <summary>Named assertions on the role and permission names of the admin authorization map.</summary>
internal static class AdminPermissionAssertions
{
    /// <summary>Asserts that the actual names are exactly the expected names under ordinal comparison, none extra and none missing.</summary>
    internal static void ShouldHoldExactly(this IEnumerable<string> actual, IEnumerable<string> expected)
    {
        actual.Except(expected, StringComparer.Ordinal).ShouldBeEmpty();
        expected.Except(actual, StringComparer.Ordinal).ShouldBeEmpty();
    }
}
