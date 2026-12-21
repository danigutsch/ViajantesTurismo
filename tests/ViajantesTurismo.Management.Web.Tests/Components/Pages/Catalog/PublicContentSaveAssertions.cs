namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Assertions on what the content editor sent to the API.</summary>
internal static class PublicContentSaveAssertions
{
    /// <summary>Asserts a save was sent with one Portuguese variant and returns that variant.</summary>
    public static PublicContentVariantDto ShouldHaveSavedPortugueseVariant(this FakePublicContentApiClient api) =>
        api.SavedRequest.ShouldNotBeNull().Variants.ShouldHaveSingleItem(variant => variant.Language == PublicContentLanguageTags.PortugueseBrazil);
}
