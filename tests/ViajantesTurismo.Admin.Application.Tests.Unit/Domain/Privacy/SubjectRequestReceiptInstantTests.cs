using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Privacy;

public sealed class SubjectRequestReceiptInstantTests
{
    private static readonly DateTimeOffset Now = SubjectRequestTestData.Now;

    [Theory]
    [InlineData("never")]
    [InlineData("after-it-was-opened")]
    [InlineData("local")]
    public void A_case_needs_a_UTC_receipt_instant_that_is_not_later_than_its_opening(string receipt)
    {
        // Arrange
        var receivedAt = receipt switch
        {
            "never" => default,
            "after-it-was-opened" => Now.AddMinutes(1),
            _ => Now.AddHours(-2).ToOffset(TimeSpan.FromHours(1)),
        };

        // Act
        var result = SubjectRequestCase.Open(
            Guid.CreateVersion7(), SubjectRequestKind.Access, Guid.CreateVersion7(), "case-1", receivedAt, SubjectRequestTestData.AdminId, Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["receivedAt"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_change_by_a_valid_actor_still_needs_a_UTC_instant(bool missing)
    {
        // Arrange
        var opened = SubjectRequestTestData.Opened(SubjectRequestKind.Access);
        var at = missing ? default : Now.ToOffset(TimeSpan.FromHours(1));

        // Act
        var result = opened.VerifyIdentity(IdentityVerificationMethod.KnownContactChannel, "evidence-1", SubjectRequestTestData.AdminId, at);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        opened.Status.ShouldBe(SubjectRequestStatus.AwaitingVerification);
    }
}
