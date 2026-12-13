using SharedKernel.Mediator.Transactions;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Branding;

public sealed class BrandingRecoveryCommandDeclarationTests
{
    private const string Reason = "Projection lost after restore";
    private const string Incident = "INC-42";

    [Fact]
    public void Begin_and_reseed_authorization_serialize_on_the_single_projection_fence_lock()
    {
        // Arrange
        var begin = BrandingRecoveryCommandTestData.Begin(reason: Reason);
        var authorize = BrandingRecoveryCommandTestData.Authorize(Guid.CreateVersion7(), 4, Guid.CreateVersion7(), Guid.CreateVersion7(), 1, reason: Reason, incidentReference: Incident);

        // Act
        var beginLock = ((ITransactionLockDeclaration)begin).TransactionLocks.ShouldHaveSingleItem();
        var authorizeLock = ((ITransactionLockDeclaration)authorize).TransactionLocks.ShouldHaveSingleItem();

        // Assert
        beginLock.ShouldBe("admin:branding-projection-recovery");
        authorizeLock.ShouldBe(beginLock);
    }

    [Fact]
    public void Recovery_commands_and_their_input_never_print_the_reason_reference_or_actor()
    {
        // Arrange
        var begin = BrandingRecoveryCommandTestData.Begin(reason: Reason);
        var authorize = BrandingRecoveryCommandTestData.Authorize(Guid.CreateVersion7(), 4, Guid.CreateVersion7(), Guid.CreateVersion7(), 1, reason: Reason, incidentReference: Incident);

        // Act
        string[] printed = [begin.ToString(), authorize.ToString(), authorize.Input.ToString()];

        // Assert
        printed.ShouldBe(
        [
            "BeginBrandingProjectionRecoveryCommand [redacted]",
            "AuthorizeBrandingReseedCommand [redacted]",
            "CreateBrandingReseedAuthorizationDto [redacted]",
        ]);
    }
}
