using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.UnitTests.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentTemplatesTests
{
    [Fact]
    public void IsCurrent_accepts_only_the_registered_version()
    {
        // Act and Assert
        DocumentTemplates.IsCurrent(DocumentTemplates.TourServiceContractId, DocumentTemplates.TourServiceContractVersion)
            .ShouldBeTrue();
        DocumentTemplates.IsCurrent(DocumentTemplates.TourServiceContractId, "0").ShouldBeFalse();
    }

    [Fact]
    public void IsCurrent_rejects_an_unregistered_template()
    {
        // Act and Assert
        DocumentTemplates.IsCurrent("unknown-template", "1").ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("en")]
    [InlineData("EN")]
    public void SelectTourServiceContractLocale_uses_the_declared_locale_when_omitted_or_requested(string? requestedLocale)
    {
        // Act
        var result = DocumentTemplates.SelectTourServiceContractLocale(requestedLocale);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(DocumentTemplates.TourServiceContractLocale);
        DocumentTemplates.TourServiceContractLocale.ShouldBe("en");
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en-US")]
    [InlineData("es")]
    public void SelectTourServiceContractLocale_rejects_an_unavailable_locale_without_fallback(string requestedLocale)
    {
        // Act
        var result = DocumentTemplates.SelectTourServiceContractLocale(requestedLocale);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors.Keys.ShouldBe(["locale"]);
        errors["locale"].ShouldHaveSingleItem().ShouldBe(
            $"The tour service contract template is not available in locale '{requestedLocale}'.");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("<script>")]
    [InlineData("pt_BR")]
    [InlineData("-en")]
    [InlineData("en-")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void SelectTourServiceContractLocale_rejects_a_malformed_locale_without_echoing_it(string requestedLocale)
    {
        // Act
        var result = DocumentTemplates.SelectTourServiceContractLocale(requestedLocale);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors.Keys.ShouldBe(["locale"]);
        errors["locale"].ShouldHaveSingleItem().ShouldBe("locale must be a language tag of at most 35 letters, digits, or hyphens.");
    }
}
