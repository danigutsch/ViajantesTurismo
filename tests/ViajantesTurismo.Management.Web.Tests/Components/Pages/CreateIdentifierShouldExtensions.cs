namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Assertions on the identifiers that a create form sent.</summary>
internal static class CreateIdentifierShouldExtensions
{
    /// <summary>Asserts the form was sent twice, both times with the same non-empty identifier.</summary>
    public static void ShouldRepeatOneIdentifier(this IEnumerable<Guid> sentIds)
    {
        var ids = sentIds.ToArray();
        ids.ShouldHaveCount(2);
        ids[0].ShouldNotBe(Guid.Empty);
        ids[1].ShouldBe(ids[0]);
    }
}
