using System.Net;
using SharedKernel.BuildingBlocks;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Proves that of two decisions racing to create the initial staff member one fails, and that sending it again succeeds.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentStaffFirstUsePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData("beta")]
    [InlineData("alpha")]
    public async Task The_loser_of_two_first_decisions_on_an_empty_staff_directory_conflicts_and_succeeds_when_sent_again(string secondActor)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var first = scenario.Open();
        await using var second = scenario.Open();
        await first.Migrate(ct);
        var now = scenario.Clock.GetUtcNow();
        var recipient = PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value;
        var pausedAccount = PaymentAccount.Create(Guid.CreateVersion7(), "Paused", recipient, "creator", now).Value;
        var racingAccount = PaymentAccount.Create(Guid.CreateVersion7(), "Racing", recipient, "creator", now).Value;
        await first.SeedAccount(pausedAccount, ct);
        await first.SeedAccount(racingAccount, ct);
        var verification = new VerifyPaymentAccountDto
        {
            ExpectedVersion = pausedAccount.Version,
            Confirmed = true,
            IndependentCheckAttested = true,
            Method = PaymentAccountVerificationMethodDto.BankStatement,
            CheckedAt = now
        };
        var pausedCommand = new VerifyPaymentAccountCommand(pausedAccount.Id, verification, "alpha", IdempotencyKey.From("verify-alpha"));
        var racingCommand = new VerifyPaymentAccountCommand(racingAccount.Id, verification, secondActor, IdempotencyKey.From("verify-beta"));
        await using var inserts = await scenario.HoldStaffMemberInserts(ct);

        // Act
        var paused = first.Send(pausedCommand, ct).AsTask();
        await inserts.WaitForWaiters(1, ct);
        var racing = second.Send(racingCommand, ct).AsTask();
        await inserts.WaitForWaiters(2, ct);
        await inserts.Commit(ct);
        Result<Guid>[] results = [await paused, await racing];
        var resent = results[0].IsFailure ? await first.Send(pausedCommand, ct) : await second.Send(racingCommand, ct);

        // Assert
        results.Count(result => result.IsSuccess).ShouldBe(1);
        var conflict = results.Where(result => result.IsFailure).ShouldHaveSingleItem();
        conflict.ErrorDetails.ShouldNotBeNull().Code.ShouldBe(ResultErrorCodes.ConcurrencyConflict);
        resent.IsSuccess.ShouldBeTrue();
        var members = await scenario.ReadStaffMemberSubjects(ct);
        members.ShouldHaveSingleItem().ShouldBeOneOf("alpha", secondActor);
        var pausedVerification = await first.Accounts.GetById(pausedAccount.Id, ct);
        pausedVerification.ShouldNotBeNull().ActiveStaffCount.ShouldBe(1);
        var racingVerification = await first.Accounts.GetById(racingAccount.Id, ct);
        racingVerification.ShouldNotBeNull().ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task The_loser_of_two_first_schedule_approvals_on_an_empty_staff_directory_conflicts()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var first = scenario.Open();
        await using var second = scenario.Open();
        await first.Migrate(ct);
        var pausedApproval = await first.DraftSchedule("paused", ct);
        var racingApproval = await first.DraftSchedule("racing", ct);
        await using var inserts = await scenario.HoldStaffMemberInserts(ct);

        // Act
        var paused = first.Send(pausedApproval, ct).AsTask();
        var racing = second.Send(racingApproval, ct).AsTask();
        await inserts.WaitForWaiters(2, ct);
        await inserts.Commit(ct);
        Result<Guid>[] results = [await paused, await racing];

        // Assert
        results.Count(result => result.IsSuccess).ShouldBe(1);
        var conflict = results.Where(result => result.IsFailure).ShouldHaveSingleItem();
        conflict.ErrorDetails.ShouldNotBeNull().Code.ShouldBe(ResultErrorCodes.ConcurrencyConflict);
    }

    [Fact]
    public async Task Of_four_first_schedule_approvals_sent_at_once_one_creates_the_staff_directory_and_the_others_conflict()
    {
        // Arrange
        // The pool of a test database has five connections, and the held lock uses one of them.
        const int simultaneous = 4;
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var setup = scenario.Open();
        await setup.Migrate(ct);
        var approvals = new List<ApproveBookingPaymentScheduleCommand>();
        for (var index = 0; index < simultaneous; index++)
        {
            approvals.Add(await setup.DraftSchedule($"first-{index}", ct));
        }

        await using var api = scenario.StartAdminApi();
        using var admin = api.CreateClient();
        PostgreSqlPaymentScenario.Authenticate(admin, "Admin");
        var client = new BookingPaymentsApiClient(admin);
        await using var inserts = await scenario.HoldStaffMemberInserts(ct);

        // Act
        var running = approvals.Select(approval =>
            client.ApproveSchedule(approval.BookingId, approval.ScheduleId, approval.Input, approval.IdempotencyKey.Value, ct)).ToArray();
        await inserts.WaitForWaiters(simultaneous, ct);
        await inserts.Commit(ct);
        var responses = await Task.WhenAll(running);

        // Assert
        responses.Count(response => response.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        var refused = responses.Where(response => response.StatusCode != HttpStatusCode.OK).ToArray();
        refused.Length.ShouldBe(simultaneous - 1);
        refused.ShouldAllSatisfy(response => response.StatusCode.ShouldBe(HttpStatusCode.Conflict));
        refused.ShouldAllSatisfy(response => response.ProblemCode.ShouldBe(ResultErrorCodes.ConcurrencyConflict));
        var members = await scenario.ReadStaffMemberSubjects(ct);
        members.ShouldHaveSingleItem();
        var directories = await scenario.CountStaffDirectories(ct);
        directories.ShouldBe(1L);
    }
}
