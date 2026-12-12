using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>
/// Covers the payment-instruction path of two rules: an approval keeps the second-person requirement of the staffing at
/// creation, and each generated or regenerated revision records the travelers of its booking.
/// </summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentInstructionHardeningPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task Instructions_created_with_two_active_members_still_need_a_second_person_after_the_other_member_is_deactivated()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var draft = PaymentInstructionDraftScenario.Create(scenario.Clock.GetUtcNow(), withCompanion: false);
        await using var session = scenario.Open();
        await draft.Seed(session, ct);
        await session.SeedStaff([PaymentInstructionDraftScenario.Owner, PaymentInstructionDraftScenario.Reviewer], scenario.Clock.GetUtcNow(), ct);
        var documentId = await draft.Generate(session, ct);
        scenario.Clock.CurrentInstant += TimeSpan.FromHours(1);
        await session.DeactivateStaff(PaymentInstructionDraftScenario.Reviewer, PaymentInstructionDraftScenario.Owner, scenario.Clock.GetUtcNow(), ct);
        scenario.Clock.CurrentInstant += TimeSpan.FromHours(1);

        // Act
        var approved = await PaymentInstructionDraftScenario.ApproveAsOwner(session, documentId, ct);

        // Assert
        approved.ShouldBe(FinancialErrors.IndependentReviewRequired().ConvertError<Guid>());
        var read = await session.Instructions.GetById(documentId, ct);
        var instruction = read.ShouldNotBeNull();
        instruction.Document.Status.ShouldBe(DocumentStatusDto.DraftGenerated);
        var audits = await session.ReadInstructionAudits(documentId, ct);
        audits.ShouldNotContain(item => item.Operation == PaymentInstructionAuditOperation.Approved);
    }

    [Fact]
    public async Task Instructions_created_after_the_other_member_left_are_approved_by_the_sole_member()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var draft = PaymentInstructionDraftScenario.Create(scenario.Clock.GetUtcNow(), withCompanion: false);
        await using var session = scenario.Open();
        await draft.Seed(session, ct);
        await session.SeedStaff([PaymentInstructionDraftScenario.Owner, PaymentInstructionDraftScenario.Reviewer], scenario.Clock.GetUtcNow().AddDays(-2), ct);
        await session.DeactivateStaff(PaymentInstructionDraftScenario.Reviewer, PaymentInstructionDraftScenario.Owner, scenario.Clock.GetUtcNow().AddDays(-1), ct);
        var documentId = await draft.Generate(session, ct);

        // Act
        var approved = await PaymentInstructionDraftScenario.ApproveAsOwner(session, documentId, ct);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        var read = await session.Instructions.GetById(documentId, ct);
        var instruction = read.ShouldNotBeNull();
        instruction.Document.Status.ShouldBe(DocumentStatusDto.Approved);
        instruction.Approval.SelfApproved.ShouldBeTrue();
        instruction.Approval.ActiveStaffCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Generated_instructions_record_the_travelers_of_their_booking(bool withCompanion)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var draft = PaymentInstructionDraftScenario.Create(scenario.Clock.GetUtcNow(), withCompanion);
        await using var session = scenario.Open();
        await draft.Seed(session, ct);

        // Act
        var documentId = await draft.Generate(session, ct);

        // Assert
        var travelers = await session.ReadRevisionTravelers(documentId, ct);
        Guid[] expected = draft.CompanionCustomerId is { } companionId ? [draft.PrincipalCustomerId, companionId] : [draft.PrincipalCustomerId];
        travelers.ShouldBe(expected);
        expected.Length.ShouldBe(withCompanion ? 2 : 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Regenerated_instructions_record_the_travelers_of_their_booking(bool withCompanion)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var draft = PaymentInstructionDraftScenario.Create(scenario.Clock.GetUtcNow(), withCompanion);
        await using var session = scenario.Open();
        await draft.Seed(session, ct);
        var firstId = await draft.Generate(session, ct);

        // Act
        var replacementId = await draft.Regenerate(session, firstId, ct);

        // Assert
        replacementId.ShouldNotBe(firstId);
        var travelers = await session.ReadRevisionTravelers(replacementId, ct);
        Guid[] expected = draft.CompanionCustomerId is { } companionId ? [draft.PrincipalCustomerId, companionId] : [draft.PrincipalCustomerId];
        travelers.ShouldBe(expected);
        expected.Length.ShouldBe(withCompanion ? 2 : 1);
    }
}
