using System.Net;
using System.Text;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.UnitTests.Documents;

namespace ViajantesTurismo.Admin.UnitTests.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class ContractDocumentDraftFactoryTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Keeps_the_inclusive_escaped_service_limit_for_markup_and_unicode(int bytesOverLimit)
    {
        // Arrange
        const string service = "<a title=\"é\">'&中\U0001F680\uD800</a>";
        const string separator = ", ";
        var serviceBytes = Encoding.UTF8.GetByteCount(WebUtility.HtmlEncode(service));
        var expectedBytes = DocumentLimits.MaxFinalizedArtifactBytes + bytesOverLimit;
        var remaining = expectedBytes - serviceBytes - separator.Length;
        string[] services = [service, new('x', remaining)];
        var joined = string.Join(separator, services);
        var escapedBytes = Encoding.UTF8.GetByteCount(WebUtility.HtmlEncode(joined));
        var booking = DtoBuilders.BuildBookingDto();
        var tour = DtoBuilders.BuildTourDto(includedServices: services);
        var branding = DocumentBrandingSnapshotFactory.FromProjection(
            DocumentBrandingTestData.ProjectionMatching(DocumentDraftTestData.CreateBrandingSettings(), 1));

        // Act
        var result = ContractDocumentDraftFactory.Create(booking, tour, DocumentTemplates.TourServiceContractId,
            DocumentTemplates.TourServiceContractVersion, branding);

        // Assert
        escapedBytes.ShouldBe(expectedBytes);
        if (bytesOverLimit == 0)
        {
            result.IsSuccess.ShouldBeTrue();
            var includedServices = result.Value.Fields.ShouldHaveSingleItem(field => field.FieldId == "included-services");
            includedServices.Value.ShouldBe(joined);
        }
        else
        {
            result.Status.ShouldBe(ResultStatus.Invalid);
            var expectedError = DocumentErrors.ArtifactContentTooLarge();
            result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(expectedError.ErrorDetails?.Detail);
        }
    }
}
