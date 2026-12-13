using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

public sealed class PhotoCreditReviewServiceTests
{
    private const string Admin = "sole-admin";

    [Fact]
    public async Task A_sole_admin_records_approves_and_publishes_with_one_audit_record_per_step()
    {
        // Arrange
        var scenario = await PhotoCreditReviewScenario.WithImage();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var recorded = await scenario.Service.Record(scenario.ImageId, PhotoCreditTestData.Fields(), Admin, ct);
        var approved = await scenario.Service.Approve(scenario.ImageId, Admin, ct);
        var published = await scenario.Service.Publish(scenario.ImageId, Admin, ct);

        // Assert
        recorded.IsSuccess.ShouldBeTrue();
        approved.IsSuccess.ShouldBeTrue();
        published.IsSuccess.ShouldBeTrue();
        published.Value.Credit.Status.ShouldBe(PhotoCreditStatus.Published);
        published.Value.Audit.Select(record => record.Operation)
            .ShouldBe([PhotoCreditOperation.Record, PhotoCreditOperation.Approve, PhotoCreditOperation.Publish]);
        published.Value.Audit.ShouldAllSatisfy(record =>
        {
            record.ActorId.ShouldBe(Admin);
            record.OccurredAt.ShouldBe(scenario.Now);
        });
        var publicCredits = await scenario.Credits.ListPublished([scenario.ImageId], ct);
        publicCredits.Keys.ShouldHaveSingleItem().ShouldBe(scenario.ImageId);
    }

    [Fact]
    public async Task Withdrawing_removes_the_public_credit_and_keeps_the_audit()
    {
        // Arrange
        var scenario = await PhotoCreditReviewScenario.WithPublishedCredit(Admin);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var withdrawn = await scenario.Service.Withdraw(scenario.ImageId, Admin, ct);

        // Assert
        withdrawn.IsSuccess.ShouldBeTrue();
        withdrawn.Value.Credit.Status.ShouldBe(PhotoCreditStatus.Withdrawn);
        withdrawn.Value.Audit.Count.ShouldBe(4);
        withdrawn.Value.Audit[^1].Operation.ShouldBe(PhotoCreditOperation.Withdraw);
        var publicCredits = await scenario.Credits.ListPublished([scenario.ImageId], ct);
        publicCredits.ShouldBeEmpty();
    }

    [Fact]
    public async Task Recording_for_a_missing_image_is_not_found_and_saves_nothing()
    {
        // Arrange
        var scenario = await PhotoCreditReviewScenario.WithImage();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var result = await scenario.Service.Record(Guid.CreateVersion7(), PhotoCreditTestData.Fields(), Admin, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Credits.AuditRecords.ShouldBeEmpty();
    }

    [Fact]
    public async Task Approving_without_a_recorded_credit_is_not_found()
    {
        // Arrange
        var scenario = await PhotoCreditReviewScenario.WithImage();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var result = await scenario.Service.Approve(scenario.ImageId, Admin, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task Invalid_fields_are_rejected_without_an_audit_record()
    {
        // Arrange
        var scenario = await PhotoCreditReviewScenario.WithImage();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var result = await scenario.Service.Record(scenario.ImageId, PhotoCreditTestData.Fields(creatorName: " "), Admin, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scenario.Credits.AuditRecords.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_change_without_an_actor_is_rejected_and_not_saved()
    {
        // Arrange
        var scenario = await PhotoCreditReviewScenario.WithImage();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var result = await scenario.Service.Record(scenario.ImageId, PhotoCreditTestData.Fields(), " ", ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var saved = await scenario.Credits.GetCredit(scenario.ImageId, ct);
        saved.ShouldBeNull();
    }

    [Fact]
    public async Task A_transition_from_the_wrong_state_is_a_conflict_without_an_audit_record()
    {
        // Arrange
        var scenario = await PhotoCreditReviewScenario.WithImage();
        var ct = TestContext.Current.CancellationToken;
        await scenario.Service.Record(scenario.ImageId, PhotoCreditTestData.Fields(), Admin, ct);

        // Act
        var result = await scenario.Service.Publish(scenario.ImageId, Admin, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Credits.AuditRecords.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Recording_again_revises_the_credit_and_withdraws_it_from_public_output()
    {
        // Arrange
        var scenario = await PhotoCreditReviewScenario.WithPublishedCredit(Admin);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var revised = await scenario.Service.Record(scenario.ImageId, PhotoCreditTestData.Fields(creatorName: "Bruno Costa"), Admin, ct);

        // Assert
        revised.IsSuccess.ShouldBeTrue();
        revised.Value.Credit.Status.ShouldBe(PhotoCreditStatus.Recorded);
        revised.Value.Credit.CreatorName.ShouldBe("Bruno Costa");
        revised.Value.Audit.Count.ShouldBe(4);
        var publicCredits = await scenario.Credits.ListPublished([scenario.ImageId], ct);
        publicCredits.ShouldBeEmpty();
    }

    [Fact]
    public async Task Reading_returns_the_credit_with_its_audit_history()
    {
        // Arrange
        var scenario = await PhotoCreditReviewScenario.WithPublishedCredit(Admin);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var review = await scenario.Service.Get(scenario.ImageId, ct);

        // Assert
        review.IsSuccess.ShouldBeTrue();
        review.Value.Audit.Count.ShouldBe(3);
    }
}
