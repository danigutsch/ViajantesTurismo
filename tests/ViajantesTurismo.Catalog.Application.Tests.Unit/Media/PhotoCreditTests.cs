using SharedKernel.ContentRights;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

public sealed class PhotoCreditTests
{
    [Fact]
    public void Recording_a_credit_keeps_it_private_until_it_is_approved_and_published()
    {
        // Arrange
        var imageId = Guid.CreateVersion7();

        // Act
        var result = PhotoCredit.Record(imageId, PhotoCreditTestData.Fields());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var credit = result.Value;
        credit.ImageId.ShouldBe(imageId);
        credit.Status.ShouldBe(PhotoCreditStatus.Recorded);
        credit.IsPublished.ShouldBeFalse();
        credit.GetPublicCredit().ShouldBeNull();
    }

    [Fact]
    public void A_single_admin_can_record_approve_and_publish_a_credit()
    {
        // Arrange
        var credit = PhotoCredit.Record(Guid.CreateVersion7(), PhotoCreditTestData.Fields()).Value;

        // Act
        var approval = credit.Approve();
        var publication = credit.Publish();

        // Assert
        approval.IsSuccess.ShouldBeTrue();
        publication.IsSuccess.ShouldBeTrue();
        credit.Status.ShouldBe(PhotoCreditStatus.Published);
        credit.IsPublished.ShouldBeTrue();
    }

    [Fact]
    public void Each_change_of_a_credit_gives_it_a_new_version_and_a_refused_change_does_not()
    {
        // Arrange
        var credit = PhotoCredit.Record(Guid.CreateVersion7(), PhotoCreditTestData.Fields()).Value;
        var recorded = credit.Version;

        // Act
        var refused = credit.Publish();
        var afterRefusal = credit.Version;
        credit.Approve();
        credit.Publish();
        credit.Revise(PhotoCreditTestData.Fields(creatorName: "Bruno Costa"));
        credit.Withdraw();

        // Assert
        recorded.ShouldBe(1);
        refused.IsFailure.ShouldBeTrue();
        afterRefusal.ShouldBe(1);
        credit.Version.ShouldBe(5);
    }

    [Fact]
    public void A_published_credit_exposes_only_the_approved_public_fields()
    {
        // Arrange
        var credit = PhotoCreditTestData.Published(PhotoCreditTestData.Fields(workTitle: "Pôr do sol na Serra"));

        // Act
        var publicCredit = credit.GetPublicCredit();

        // Assert
        publicCredit.ShouldNotBeNull();
        publicCredit.Title.ShouldBe("Pôr do sol na Serra");
        var creator = publicCredit.Parties.ShouldHaveSingleItem();
        creator.ShouldBe(new ContentCreditParty("Ana Silva", ContentCreditRole.Creator, ContentCreditEntityKind.Person));
        publicCredit.OriginalSourceUrl.ShouldNotBeNull().Value.ShouldBe("https://archive.example.org/photos/serra");
        publicCredit.License.Kind.ShouldBe(ContentLicenseKind.CcBy);
        publicCredit.License.CanonicalTermsUrl.ShouldNotBeNull().Value.ShouldBe("https://creativecommons.org/licenses/by/4.0/");
        publicCredit.CreditLine.ShouldBeNull();
        publicCredit.CopyrightNotice.ShouldBeNull();
        publicCredit.ModificationNotice.ShouldBeNull();
        publicCredit.PreviousModificationNotices.ShouldBeEmpty();
    }

    [Fact]
    public void A_published_credit_without_a_source_address_preserves_the_creator()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields(sourceUrl: null);
        var credit = PhotoCreditTestData.Published(fields);

        // Act
        var publicCredit = credit.GetPublicCredit();

        // Assert
        publicCredit.ShouldNotBeNull();
        publicCredit.OriginalSourceUrl.ShouldBeNull();
        publicCredit.Parties.ShouldHaveSingleItem().Name.ShouldBe(fields.CreatorName);
    }

    [Fact]
    public void An_approved_credit_is_not_public_until_it_is_published()
    {
        // Arrange
        var credit = PhotoCredit.Record(Guid.CreateVersion7(), PhotoCreditTestData.Fields()).Value;

        // Act
        credit.Approve();

        // Assert
        credit.Status.ShouldBe(PhotoCreditStatus.Approved);
        credit.GetPublicCredit().ShouldBeNull();
    }

    [Fact]
    public void Withdrawing_a_published_credit_removes_it_from_public_output()
    {
        // Arrange
        var credit = PhotoCreditTestData.Published(PhotoCreditTestData.Fields());

        // Act
        var result = credit.Withdraw();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        credit.Status.ShouldBe(PhotoCreditStatus.Withdrawn);
        credit.IsPublished.ShouldBeFalse();
        credit.GetPublicCredit().ShouldBeNull();
    }

    [Fact]
    public void Revising_a_published_credit_withdraws_it_from_public_output_until_it_is_approved_again()
    {
        // Arrange
        var credit = PhotoCreditTestData.Published(PhotoCreditTestData.Fields());

        // Act
        var result = credit.Revise(PhotoCreditTestData.Fields(creatorName: "Bruno Costa"));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        credit.Status.ShouldBe(PhotoCreditStatus.Recorded);
        credit.CreatorName.ShouldBe("Bruno Costa");
        credit.GetPublicCredit().ShouldBeNull();
    }

    [Fact]
    public void A_withdrawn_credit_can_be_recorded_again()
    {
        // Arrange
        var credit = PhotoCreditTestData.Published(PhotoCreditTestData.Fields());
        credit.Withdraw();

        // Act
        var result = credit.Revise(PhotoCreditTestData.Fields());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        credit.Status.ShouldBe(PhotoCreditStatus.Recorded);
    }

    [Theory]
    [InlineData(PhotoCreditOperation.Approve, PhotoCreditStatus.Approved)]
    [InlineData(PhotoCreditOperation.Approve, PhotoCreditStatus.Published)]
    [InlineData(PhotoCreditOperation.Approve, PhotoCreditStatus.Withdrawn)]
    [InlineData(PhotoCreditOperation.Publish, PhotoCreditStatus.Recorded)]
    [InlineData(PhotoCreditOperation.Publish, PhotoCreditStatus.Published)]
    [InlineData(PhotoCreditOperation.Publish, PhotoCreditStatus.Withdrawn)]
    [InlineData(PhotoCreditOperation.Withdraw, PhotoCreditStatus.Withdrawn)]
    public void A_transition_from_the_wrong_state_is_a_conflict(PhotoCreditOperation operation, PhotoCreditStatus from)
    {
        // Arrange
        var credit = PhotoCreditTestData.InStatus(from);

        // Act
        var result = PhotoCreditTestData.Apply(credit, operation);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        credit.Status.ShouldBe(from);
    }

    [Theory]
    [InlineData(PhotoCreditStatus.Recorded)]
    [InlineData(PhotoCreditStatus.Approved)]
    [InlineData(PhotoCreditStatus.Published)]
    public void A_recorded_approved_or_published_credit_can_be_withdrawn(PhotoCreditStatus from)
    {
        // Arrange
        var credit = PhotoCreditTestData.InStatus(from);

        // Act
        var result = credit.Withdraw();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        credit.Status.ShouldBe(PhotoCreditStatus.Withdrawn);
    }

    [Fact]
    public void Recording_requires_a_credit_name()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields(creatorName: "   ");

        // Act
        var result = PhotoCredit.Record(Guid.CreateVersion7(), fields);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldContain(nameof(PhotoCreditFields.CreatorName));
    }

    [Theory]
    [InlineData("not a url", nameof(PhotoCreditFields.SourceUrl))]
    [InlineData("ftp://archive.example.org/serra", nameof(PhotoCreditFields.SourceUrl))]
    public void Recording_rejects_an_invalid_source_address(string sourceAddress, string expectedField)
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields(sourceUrl: sourceAddress);

        // Act
        var result = PhotoCredit.Record(Guid.CreateVersion7(), fields);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldContain(expectedField);
    }

    [Fact]
    public void Recording_rejects_terms_that_do_not_match_the_declared_license()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields(license: ContentLicenseKind.CcBySa, licenseTermsUrl: "https://creativecommons.org/licenses/by/4.0/");

        // Act
        var result = PhotoCredit.Record(Guid.CreateVersion7(), fields);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldContain(nameof(PhotoCreditFields.LicenseTermsUrl));
    }

    [Fact]
    public void Recording_rejects_a_work_title_longer_than_the_catalog_limit()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields(workTitle: new string('t', CatalogDomainLimits.MaxPhotoCreditTextLength + 1));

        // Act
        var result = PhotoCredit.Record(Guid.CreateVersion7(), fields);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldContain(nameof(PhotoCreditFields.WorkTitle));
    }

    [Fact]
    public void Recording_sanitizes_the_public_text()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields(creatorName: "  Ana Silva  ", workTitle: "  Serra  ");

        // Act
        var credit = PhotoCredit.Record(Guid.CreateVersion7(), fields).Value;

        // Assert
        credit.CreatorName.ShouldBe("Ana Silva");
        credit.WorkTitle.ShouldBe("Serra");
    }

    [Fact]
    public void Recording_rejects_an_empty_image_identifier()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields();

        // Act
        Action action = () => _ = PhotoCredit.Record(Guid.Empty, fields);

        // Assert
        action.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void Recording_rejects_an_undefined_creator_kind()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields() with
        {
            CreatorKind = (ContentCreditEntityKind)99,
        };

        // Act
        var result = PhotoCredit.Record(Guid.CreateVersion7(), fields);

        // Assert
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldContain(nameof(PhotoCreditFields.CreatorKind));
    }

    [Fact]
    public void Recording_removes_control_characters_and_repeated_spaces_from_public_text()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields(creatorName: "Ana\u0007 Silva", workTitle: "Sunrise\u0007 over  Serra");

        // Act
        var credit = PhotoCredit.Record(Guid.CreateVersion7(), fields).Value;

        // Assert
        credit.CreatorName.ShouldBe("Ana Silva");
        credit.WorkTitle.ShouldBe("Sunrise over Serra");
    }

    [Fact]
    public void Recording_rejects_an_undefined_license()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields(license: (ContentLicenseKind)99, licenseTermsUrl: null);

        // Act
        var result = PhotoCredit.Record(Guid.CreateVersion7(), fields);

        // Assert
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldContain(nameof(PhotoCreditFields.License));
    }

    [Fact]
    public void Recording_rejects_an_unreadable_terms_address()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields(license: ContentLicenseKind.CustomTerms, licenseTermsUrl: "terms page");

        // Act
        var result = PhotoCredit.Record(Guid.CreateVersion7(), fields);

        // Assert
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldContain(nameof(PhotoCreditFields.LicenseTermsUrl));
    }

    [Fact]
    public void An_invalid_revision_leaves_the_published_credit_unchanged()
    {
        // Arrange
        var credit = PhotoCreditTestData.Published(PhotoCreditTestData.Fields());

        // Act
        var result = credit.Revise(PhotoCreditTestData.Fields(creatorName: ""));

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        credit.Status.ShouldBe(PhotoCreditStatus.Published);
        credit.CreatorName.ShouldBe("Ana Silva");
    }

    [Theory]
    [InlineData("", nameof(PhotoCreditFields.CreatorName))]
    [InlineData("Bruno Costa", nameof(PhotoCreditFields.LicenseTermsUrl))]
    public void A_rejected_revision_reports_the_first_failing_validation_stage_and_preserves_the_public_fields(string name, string expectedField)
    {
        // Arrange
        var original = PhotoCreditTestData.Fields();
        var credit = PhotoCreditTestData.Published(original);
        var replacement = PhotoCreditTestData.Fields(creatorName: name, license: ContentLicenseKind.CcBySa);

        // Act
        var result = credit.Revise(replacement);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldHaveSingleItem().ShouldBe(expectedField);
        credit.Fields.ShouldBe(original);
        credit.IsPublished.ShouldBeTrue();
    }

    [Fact]
    public void Recording_requires_fields()
    {
        // Arrange
        var imageId = Guid.CreateVersion7();

        // Act
        Action action = () => _ = PhotoCredit.Record(imageId, null!);

        // Assert
        action.ShouldThrow<ArgumentNullException>();
    }
}
