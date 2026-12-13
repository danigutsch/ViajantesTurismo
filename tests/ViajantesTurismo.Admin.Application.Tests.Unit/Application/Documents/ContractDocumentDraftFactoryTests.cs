using System.Net;
using System.Text;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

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
            DocumentBrandingTestData.ProjectionMatching(DocumentBrandingTestData.CreateSettings(), 1));

        // Act
        var result = ContractDocumentDraftFactory.Create(booking, tour, DocumentTemplates.TourServiceContract, branding);

        // Assert
        escapedBytes.ShouldBe(expectedBytes);
        if (bytesOverLimit == 0)
        {
            result.IsSuccess.ShouldBeTrue();
            var includedServices = result.Value.Content.ReviewedFields().ShouldHaveSingleItem(field => field.Id == "included-services");
            includedServices.Value.ShouldBe(joined);
        }
        else
        {
            result.Status.ShouldBe(ResultStatus.Invalid);
            var expectedError = DocumentErrors.ArtifactContentTooLarge();
            result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(expectedError.ErrorDetails?.Detail);
        }
    }

    [Fact]
    public void Binds_one_classified_source_bound_field_set_for_the_primary_traveler_only_when_there_is_no_companion()
    {
        // Arrange
        var booking = DtoBuilders.BuildBookingDto(customerName: "Ada Lovelace", principalBikeType: BikeTypeDto.EBike);

        // Act
        var result = ContractDraftSourceTestData.CreateDraft(booking, DtoBuilders.BuildTourDto());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var fields = result.Value.Content.ReviewedFields();
        ContractDraftSourceTestData.ShouldBeSourceBoundPersonalData(fields, "primary-traveler-name", "Primary traveler", "Ada Lovelace");
        ContractDraftSourceTestData.ShouldBeSourceBoundPersonalData(fields, "primary-traveler-bike-type", "Primary traveler bike", "EBike");
        fields.ShouldNotContain(field => field.Id.StartsWith("companion", StringComparison.Ordinal));
        fields.ShouldNotContain(field => field.Id == "customer-name");
    }

    [Fact]
    public void Binds_a_classified_source_bound_field_set_for_each_traveler_when_the_booking_has_a_companion()
    {
        // Arrange
        var booking = DtoBuilders.BuildBookingDto(
            customerName: "Ada Lovelace",
            companionId: Guid.CreateVersion7(),
            companionName: "Charles Babbage",
            principalBikeType: BikeTypeDto.Regular,
            companionBikeType: BikeTypeDto.None);

        // Act
        var result = ContractDraftSourceTestData.CreateDraft(booking, DtoBuilders.BuildTourDto());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var fields = result.Value.Content.ReviewedFields();
        ContractDraftSourceTestData.ShouldBeSourceBoundPersonalData(fields, "primary-traveler-name", "Primary traveler", "Ada Lovelace");
        ContractDraftSourceTestData.ShouldBeSourceBoundPersonalData(fields, "primary-traveler-bike-type", "Primary traveler bike", "Regular");
        ContractDraftSourceTestData.ShouldBeSourceBoundPersonalData(fields, "companion-traveler-1-name", "Companion traveler 1", "Charles Babbage");
        ContractDraftSourceTestData.ShouldBeSourceBoundPersonalData(fields, "companion-traveler-1-bike-type", "Companion traveler 1 bike", "None");
        fields.ShouldNotContain(field => field.Id == "companion-name");
    }

    [Theory]
    [InlineData("primary-name", "  ", "primary-traveler-name")]
    [InlineData("companion-name", null, "companion-traveler-1-name")]
    [InlineData("companion-name", "", "companion-traveler-1-name")]
    [InlineData("tour-name", "", "tour-name")]
    public void Missing_customer_companion_or_tour_text_returns_a_validation_result(
        string source, string? value, string expectedField)
    {
        // Arrange
        var (booking, tour) = ContractDraftSourceTestData.WithSourceValue(
            DtoBuilders.BuildBookingDto(companionId: Guid.CreateVersion7(), companionName: "Charles Babbage"),
            DtoBuilders.BuildTourDto(),
            source,
            value);

        // Act
        var result = ContractDraftSourceTestData.CreateDraft(booking, tour);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
    }

    [Theory]
    [InlineData(true, "companion-traveler-1-bike-type")]
    [InlineData(false, "primary-traveler-bike-type")]
    public void Missing_or_unknown_traveler_bike_type_returns_a_validation_result(bool companion, string expectedField)
    {
        // Arrange
        var booking = DtoBuilders.BuildBookingDto(companionId: Guid.CreateVersion7(), companionName: "Charles Babbage");
        booking = companion
            ? booking with
            {
                CompanionBikeType = null
            }
            : booking with
            {
                PrincipalBikeType = (BikeTypeDto)99
            };

        // Act
        var result = ContractDraftSourceTestData.CreateDraft(booking, DtoBuilders.BuildTourDto());

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
    }

    [Theory]
    [InlineData("primary-name", "primary-traveler-name", DocumentLimits.MaxTravelerNameLength, 0)]
    [InlineData("primary-name", "primary-traveler-name", DocumentLimits.MaxTravelerNameLength, 1)]
    [InlineData("companion-name", "companion-traveler-1-name", DocumentLimits.MaxTravelerNameLength, 0)]
    [InlineData("companion-name", "companion-traveler-1-name", DocumentLimits.MaxTravelerNameLength, 1)]
    [InlineData("tour-name", "tour-name", AdminDomainLimits.MaxNameLength, 0)]
    [InlineData("tour-name", "tour-name", AdminDomainLimits.MaxNameLength, 1)]
    public void Oversized_customer_companion_or_tour_text_returns_a_validation_result(
        string source, string expectedField, int maxLength, int charactersOverLimit)
    {
        // Arrange
        var (booking, tour) = ContractDraftSourceTestData.WithSourceValue(
            DtoBuilders.BuildBookingDto(companionId: Guid.CreateVersion7(), companionName: "Charles Babbage"),
            DtoBuilders.BuildTourDto(),
            source,
            new string('a', maxLength + charactersOverLimit));

        // Act
        var result = ContractDraftSourceTestData.CreateDraft(booking, tour);

        // Assert
        if (charactersOverLimit == 0)
        {
            result.IsSuccess.ShouldBeTrue();
        }
        else
        {
            result.Status.ShouldBe(ResultStatus.Invalid);
            result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
        }
    }

    [Theory]
    [InlineData("primary-bike")]
    [InlineData("companion-bike")]
    [InlineData("companion-name")]
    [InlineData("companion-removed")]
    public void Source_version_changes_when_bound_traveler_data_changes(string change)
    {
        // Arrange
        var booking = DtoBuilders.BuildBookingDto(
            companionId: Guid.CreateVersion7(),
            companionName: "Charles Babbage",
            principalBikeType: BikeTypeDto.Regular,
            companionBikeType: BikeTypeDto.Regular);
        var tour = DtoBuilders.BuildTourDto();
        var changed = change switch
        {
            "primary-bike" => booking with { PrincipalBikeType = BikeTypeDto.EBike },
            "companion-bike" => booking with { CompanionBikeType = BikeTypeDto.EBike },
            "companion-name" => booking with { CompanionName = "Mary Somerville" },
            "companion-removed" => booking with { CompanionId = null, CompanionName = null, CompanionBikeType = null },
            _ => throw new ArgumentOutOfRangeException(nameof(change), change, "Unsupported traveler change."),
        };

        // Act
        var original = ContractDocumentDraftFactory.CreateSourceVersion(booking, tour);
        var updated = ContractDocumentDraftFactory.CreateSourceVersion(changed, tour);

        // Assert
        updated.ShouldNotBe(original);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stamps_the_registered_template_identity_and_preserves_its_field_order_followed_by_its_legal_clauses(bool hasCompanion)
    {
        // Arrange
        var booking = DtoBuilders.BuildBookingDto(
            companionId: hasCompanion ? Guid.CreateVersion7() : null,
            companionName: hasCompanion ? "Charles Babbage" : null);
        var template = DocumentTemplates.TourServiceContract;

        // Act
        var result = ContractDraftSourceTestData.CreateDraft(booking, DtoBuilders.BuildTourDto());

        // Assert
        result.Value.Origin.TemplateId.ShouldBe(template.Id);
        result.Value.Origin.TemplateVersion.ShouldBe(template.Version);
        var expectedOrder = template.FieldOrder
            .Where(fieldId => hasCompanion || !fieldId.StartsWith("companion-", StringComparison.Ordinal))
            .Concat(template.LegalText.ShouldNotBeNull().Clauses.Select(clause => clause.FieldId))
            .ToArray();
        result.Value.Content.ReviewedFields().Select(field => field.Id).ShouldBe(expectedOrder);
    }
}
