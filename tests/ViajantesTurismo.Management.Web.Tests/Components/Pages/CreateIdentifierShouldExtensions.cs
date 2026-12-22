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

    /// <summary>Asserts the form was sent three times: again with the identifier of the first send, then once more with a new identifier; none is empty.</summary>
    public static void ShouldRepeatThenRenewIdentifier(this IReadOnlyList<Guid> sentIds)
    {
        sentIds.ShouldHaveCount(3);
        sentIds.ShouldNotContain(Guid.Empty);
        sentIds[1].ShouldBe(sentIds[0]);
        sentIds[2].ShouldNotBe(sentIds[0]);
    }
}
