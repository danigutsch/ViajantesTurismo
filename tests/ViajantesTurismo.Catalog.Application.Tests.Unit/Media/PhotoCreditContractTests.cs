using SharedKernel.ContentRights;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

public sealed class PhotoCreditContractTests
{
    public static TheoryData<CatalogPhotoCreditLicense> ContractLicenses => [.. Enum.GetValues<CatalogPhotoCreditLicense>()];

    public static TheoryData<ContentLicenseKind> RightsLicenses => [.. Enum.GetValues<ContentLicenseKind>()];

    [Theory]
    [MemberData(nameof(ContractLicenses))]
    public void Every_contract_license_maps_to_a_rights_declaration_and_back(CatalogPhotoCreditLicense license)
    {
        // Arrange
        var dto = new CatalogPhotoCreditDto { CreatorName = "Ana Silva", License = license };

        // Act
        var fields = PhotoCreditContract.ToFields(dto);

        // Assert
        fields.IsSuccess.ShouldBeTrue();
        PhotoCreditContract.ToDto(fields.Value).License.ShouldBe(license);
    }

    [Theory]
    [MemberData(nameof(RightsLicenses))]
    public void Every_rights_declaration_has_a_contract_license(ContentLicenseKind license)
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields(license: license, licenseTermsUrl: null);

        // Act
        var dto = PhotoCreditContract.ToDto(fields);

        // Assert
        PhotoCreditContract.ToFields(dto).Value.License.ShouldBe(license);
    }

    [Fact]
    public void Contract_fields_carry_the_reviewed_values()
    {
        // Arrange
        var dto = new CatalogPhotoCreditDto
        {
            CreatorName = "Mountain Archive",
            CreatorKind = CatalogPhotoCreditCreatorKind.Organization,
            WorkTitle = "Pôr do sol na Serra",
            SourceUrl = new Uri("https://archive.example.org/photos/serra"),
            License = CatalogPhotoCreditLicense.CcBySa,
            LicenseTermsUrl = new Uri("https://creativecommons.org/licenses/by-sa/4.0/"),
        };

        // Act
        var fields = PhotoCreditContract.ToFields(dto).Value;

        // Assert
        fields.CreatorName.ShouldBe("Mountain Archive");
        fields.CreatorKind.ShouldBe(ContentCreditEntityKind.Organization);
        fields.WorkTitle.ShouldBe("Pôr do sol na Serra");
        fields.SourceUrl.ShouldNotBeNull().Value.ShouldBe("https://archive.example.org/photos/serra");
        fields.License.ShouldBe(ContentLicenseKind.CcBySa);
        fields.LicenseTermsUrl.ShouldNotBeNull().Value.ShouldBe("https://creativecommons.org/licenses/by-sa/4.0/");
    }

    [Fact]
    public void A_relative_source_address_is_a_field_error()
    {
        // Arrange
        var dto = new CatalogPhotoCreditDto { CreatorName = "Ana Silva", SourceUrl = new Uri("/photos/serra", UriKind.Relative) };

        // Act
        var fields = PhotoCreditContract.ToFields(dto);

        // Assert
        fields.Status.ShouldBe(ResultStatus.Invalid);
        fields.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldContain(nameof(CatalogPhotoCreditDto.SourceUrl));
    }

    [Theory]
    [InlineData(PhotoCreditStatus.Recorded)]
    [InlineData(PhotoCreditStatus.Approved)]
    [InlineData(PhotoCreditStatus.Withdrawn)]
    public void Only_a_published_credit_has_a_public_contract(PhotoCreditStatus status)
    {
        // Arrange
        var credit = PhotoCreditTestData.InStatus(status);

        // Act
        var dto = PhotoCreditContract.ToPublicDto(credit);

        // Assert
        dto.ShouldBeNull();
    }

    [Fact]
    public void A_published_credit_has_its_reviewed_public_contract()
    {
        // Arrange
        var credit = PhotoCreditTestData.Published(PhotoCreditTestData.Fields(workTitle: "Pôr do sol na Serra"));

        // Act
        var dto = PhotoCreditContract.ToPublicDto(credit);

        // Assert
        dto.ShouldNotBeNull();
        dto.CreatorName.ShouldBe("Ana Silva");
        dto.CreatorKind.ShouldBe(CatalogPhotoCreditCreatorKind.Person);
        dto.WorkTitle.ShouldBe("Pôr do sol na Serra");
        dto.License.ShouldBe(CatalogPhotoCreditLicense.CcBy);
        dto.LicenseTermsUrl.ShouldBe(new Uri("https://creativecommons.org/licenses/by/4.0/"));
    }

    [Theory]
    [InlineData(ContentCreditEntityKind.Unknown, CatalogPhotoCreditCreatorKind.Unknown)]
    [InlineData(ContentCreditEntityKind.Person, CatalogPhotoCreditCreatorKind.Person)]
    [InlineData(ContentCreditEntityKind.Organization, CatalogPhotoCreditCreatorKind.Organization)]
    public void Every_creator_kind_has_a_contract_kind_that_maps_back(ContentCreditEntityKind kind, CatalogPhotoCreditCreatorKind expected)
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields() with
        {
            CreatorKind = kind
        };

        // Act
        var dto = PhotoCreditContract.ToDto(fields);
        var restored = PhotoCreditContract.ToFields(dto);

        // Assert
        dto.CreatorKind.ShouldBe(expected);
        restored.Value.CreatorKind.ShouldBe(kind);
    }

    [Fact]
    public void A_missing_credit_has_no_public_contract()
    {
        // Arrange
        PhotoCredit? credit = null;

        // Act
        var dto = PhotoCreditContract.ToPublicDto(credit);

        // Assert
        dto.ShouldBeNull();
    }

    [Theory]
    [InlineData(PhotoCreditStatus.Recorded, CatalogPhotoCreditStatus.Recorded)]
    [InlineData(PhotoCreditStatus.Approved, CatalogPhotoCreditStatus.Approved)]
    [InlineData(PhotoCreditStatus.Published, CatalogPhotoCreditStatus.Published)]
    [InlineData(PhotoCreditStatus.Withdrawn, CatalogPhotoCreditStatus.Withdrawn)]
    public void A_review_contract_reports_the_review_status_of_the_credit(PhotoCreditStatus status, CatalogPhotoCreditStatus expected)
    {
        // Arrange
        var credit = PhotoCreditTestData.InStatus(status);
        var review = new PhotoCreditReview(credit, []);

        // Act
        var dto = PhotoCreditContract.ToReviewDto(review);

        // Assert
        dto.ImageId.ShouldBe(credit.ImageId);
        dto.Status.ShouldBe(expected);
        dto.Credit.CreatorName.ShouldBe("Ana Silva");
        dto.Credit.License.ShouldBe(CatalogPhotoCreditLicense.CcBy);
        dto.Audit.ShouldBeEmpty();
    }

    [Fact]
    public void A_review_contract_lists_every_audited_change_with_its_actor_and_time_in_the_given_order()
    {
        // Arrange
        var credit = PhotoCreditTestData.InStatus(PhotoCreditStatus.Withdrawn);
        var recordedAt = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        PhotoCreditOperation[] operations =
            [PhotoCreditOperation.Record, PhotoCreditOperation.Approve, PhotoCreditOperation.Publish, PhotoCreditOperation.Withdraw];
        var audit = operations.Select((operation, index) => PhotoCreditTestData.Audit(credit, operation, recordedAt.AddMinutes(index))).ToArray();

        // Act
        var dto = PhotoCreditContract.ToReviewDto(new PhotoCreditReview(credit, audit));

        // Assert
        dto.Audit.ShouldBe(
        [
            new CatalogPhotoCreditAuditEntryDto(CatalogPhotoCreditOperation.Record, "sole-admin", recordedAt),
            new CatalogPhotoCreditAuditEntryDto(CatalogPhotoCreditOperation.Approve, "sole-admin", recordedAt.AddMinutes(1)),
            new CatalogPhotoCreditAuditEntryDto(CatalogPhotoCreditOperation.Publish, "sole-admin", recordedAt.AddMinutes(2)),
            new CatalogPhotoCreditAuditEntryDto(CatalogPhotoCreditOperation.Withdraw, "sole-admin", recordedAt.AddMinutes(3))
        ]);
    }
}
