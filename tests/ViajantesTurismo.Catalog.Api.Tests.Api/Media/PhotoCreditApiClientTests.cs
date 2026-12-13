using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Media;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class PhotoCreditApiClientTests
{
    [Fact]
    public async Task The_management_client_runs_the_whole_credit_workflow_for_a_sole_admin()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("client", "Caption", ct);
        using var admin = scope.CreateCatalogCaller("Admin");
        var client = new CatalogPhotoCreditsApiClient(admin);

        // Act
        var missing = await client.GetCredit(imageId, ct);
        var recorded = await client.RecordCredit(imageId, PhotoCreditRequests.Credit(), entityTag: null, ct);
        var approved = await client.ApproveCredit(imageId, recorded.ETag.ShouldNotBeNull(), ct);
        var published = await client.PublishCredit(imageId, approved.ETag.ShouldNotBeNull(), ct);
        var withdrawn = await client.WithdrawCredit(imageId, published.ETag.ShouldNotBeNull(), ct);
        var read = await client.GetCredit(imageId, ct);

        // Assert
        missing.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        recorded.Value.ShouldNotBeNull().Status.ShouldBe(CatalogPhotoCreditStatus.Recorded);
        approved.Value.ShouldNotBeNull().Status.ShouldBe(CatalogPhotoCreditStatus.Approved);
        published.Value.ShouldNotBeNull().Status.ShouldBe(CatalogPhotoCreditStatus.Published);
        withdrawn.Value.ShouldNotBeNull().Status.ShouldBe(CatalogPhotoCreditStatus.Withdrawn);
        var review = read.Value.ShouldNotBeNull();
        review.Credit.LicenseTermsUrl.ShouldBe(new Uri("https://creativecommons.org/licenses/by/4.0/"));
        review.Audit.Count.ShouldBe(4);
    }

    [Fact]
    public async Task The_management_client_reports_a_rejected_credit_as_a_validation_problem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("client-invalid", "Caption", ct);
        using var admin = scope.CreateCatalogCaller("Admin");
        var client = new CatalogPhotoCreditsApiClient(admin);
        var credit = PhotoCreditRequests.Credit() with
        {
            License = CatalogPhotoCreditLicense.CcBySa,
        };

        // Act
        var outcome = await client.RecordCredit(imageId, credit, entityTag: null, ct);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        scope.PhotoCredits.AuditRecords.ShouldBeEmpty();
    }
}
