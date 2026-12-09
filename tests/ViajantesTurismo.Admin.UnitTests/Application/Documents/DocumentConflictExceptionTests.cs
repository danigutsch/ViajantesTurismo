using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Application.Customers;
using ViajantesTurismo.Admin.Application.Documents;

namespace ViajantesTurismo.Admin.UnitTests.Application.Documents;

public sealed class DocumentConflictExceptionTests
{
    [Fact]
    public void Revision_conflict_explains_itself_by_default_and_keeps_the_persistence_failure()
    {
        // Arrange
        var persistenceFailure = new InvalidOperationException("unique index violated");

        // Act
        var bare = new DocumentRevisionConflictException();
        var wrapped = new DocumentRevisionConflictException(persistenceFailure);
        var custom = new DocumentRevisionConflictException("custom conflict");
        var customWrapped = new DocumentRevisionConflictException("custom conflict", persistenceFailure);

        // Assert
        bare.Message.ShouldBe("A document revision already exists for this booking.");
        bare.InnerException.ShouldBeNull();
        wrapped.Message.ShouldBe(bare.Message);
        wrapped.InnerException.ShouldBeSameAs(persistenceFailure);
        custom.Message.ShouldBe("custom conflict");
        customWrapped.Message.ShouldBe("custom conflict");
        customWrapped.InnerException.ShouldBeSameAs(persistenceFailure);
    }

    [Fact]
    public void Booking_eligibility_conflict_explains_itself_by_default_and_keeps_the_persistence_failure()
    {
        // Arrange
        var persistenceFailure = new InvalidOperationException("check constraint violated");

        // Act
        var bare = new DocumentBookingEligibilityConflictException();
        var wrapped = new DocumentBookingEligibilityConflictException(persistenceFailure);
        var custom = new DocumentBookingEligibilityConflictException("custom conflict");
        var customWrapped = new DocumentBookingEligibilityConflictException("custom conflict", persistenceFailure);

        // Assert
        bare.Message.ShouldBe("A document draft requires an accepted booking.");
        bare.InnerException.ShouldBeNull();
        wrapped.Message.ShouldBe(bare.Message);
        wrapped.InnerException.ShouldBeSameAs(persistenceFailure);
        custom.Message.ShouldBe("custom conflict");
        customWrapped.Message.ShouldBe("custom conflict");
        customWrapped.InnerException.ShouldBeSameAs(persistenceFailure);
    }

    [Fact]
    public void Customer_email_conflict_explains_itself_by_default_and_keeps_the_persistence_failure()
    {
        // Arrange
        var persistenceFailure = new InvalidOperationException("unique index violated");

        // Act
        var wrapped = new CustomerEmailConflictException(persistenceFailure);
        var custom = new CustomerEmailConflictException("custom conflict");
        var customWrapped = new CustomerEmailConflictException("custom conflict", persistenceFailure);

        // Assert
        wrapped.Message.ShouldBe("A Customer already exists with that email.");
        wrapped.InnerException.ShouldBeSameAs(persistenceFailure);
        custom.Message.ShouldBe("custom conflict");
        customWrapped.Message.ShouldBe("custom conflict");
        customWrapped.InnerException.ShouldBeSameAs(persistenceFailure);
    }

    [Fact]
    public void Branding_recovery_failure_keeps_its_message_and_cause()
    {
        // Arrange
        var cause = new TimeoutException("projection store timed out");

        // Act
        var failure = new BrandingProjectionRecoveringException("Branding is recovering.", cause);

        // Assert
        failure.Message.ShouldBe("Branding is recovering.");
        failure.InnerException.ShouldBeSameAs(cause);
    }
}
