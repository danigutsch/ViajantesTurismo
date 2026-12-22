namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about the JSON property names of a public payload.</summary>
internal static class PropertyNamesShouldExtensions
{
    /// <summary>Verifies that the payload has properties and none of them names an admin-only customer, booking or payment field.</summary>
    public static void ShouldExposeNoAdminOnlyFields(this IReadOnlyList<string> propertyNames)
    {
        propertyNames.ShouldNotBeEmpty();
        AdminOnlyPiiFieldNames.Matching(propertyNames).ShouldBeEmpty();
    }
}
