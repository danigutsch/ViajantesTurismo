namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Checks ownership of the Admin booking, tour, and customer operations.</summary>
public sealed class AdminFeatureOwnershipTests
{
    [Theory]
    [InlineData("src/ViajantesTurismo.Admin.Api/Bookings/CancelBooking/BookingsCancelBookingEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Bookings/CompleteBooking/BookingsCompleteBookingEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Bookings/ConfirmBooking/BookingsConfirmBookingEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Bookings/CreateBooking/BookingsCreateBookingEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Bookings/DeleteBooking/BookingsDeleteBookingEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Bookings/UpdateBookingDetails/BookingsUpdateBookingDetailsEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Bookings/UpdateBookingDiscount/BookingsUpdateBookingDiscountEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Bookings/UpdateBookingNotes/BookingsUpdateBookingNotesEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Tours/CreateTour/ToursCreateTourEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Tours/UpdateTour/ToursUpdateTourEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Application/Bookings/BookingMapper.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Infrastructure/Tours/BookingConfiguration.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Infrastructure/Tours/TourConfiguration.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Infrastructure/Tours/TourStore.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Application.Tests.Unit/Application/Bookings/ConfirmBooking/ConfirmBookingCommandHandlerTests.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Application.Tests.Unit/Application/Bookings/CreateBooking/CreateBookingTimeTests.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Application.Tests.Unit/Application/Bookings/DeleteBooking/DeleteBookingCommandHandlerTests.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Application.Tests.Unit/Application/Bookings/UpdateBookingDetails/UpdateBookingDetailsCommandHandlerTests.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Application.Tests.Unit/Application/Tours/CreateTour/CreateTourCommandHandlerTests.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Api.Tests.Api/Tours/TourCurrencyEndpointTests.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Customers/CreateCustomer/CreateCustomerEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Customers/UpdateCustomer/UpdateCustomerEndpoint.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Customers/Import/CustomerImportEndpoints.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Customers/Import/CustomerImportLog.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Customers/Import/CustomerImportTelemetry.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Customers/Import/CustomerImportEndpointsCategory.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Api/Customers/Import/CommitCustomerImportFormDto.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Application/Customers/CustomerMapper.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Infrastructure/Customers/CustomerStore.cs")]
    [InlineData("src/ViajantesTurismo.Admin.Infrastructure/Customers/CustomerConfiguration.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Application.Tests.Unit/Application/Customers/CreateCustomer/CreateCustomerCommandHandlerTests.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Application.Tests.Unit/Application/Customers/UpdateCustomer/UpdateCustomerCommandHandlerTests.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Application.Tests.Unit/Api/Customers/Import/CustomerImportEndpointsTests.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Api.Tests.Api/Customers/Import/CustomerImportUploadOverKestrelTests.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Api.Tests.Api/Customers/Import/AdminImportRateLimitOverKestrelTests.cs")]
    [InlineData("tests/ViajantesTurismo.Admin.Api.Tests.Api/Customers/Import/CustomerImportKestrelScenario.cs")]
    public void Files_live_with_their_feature(string relativePath)
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var expectedPath = Path.Combine(repositoryRoot, relativePath);

        // Act
        var exists = File.Exists(expectedPath);

        // Assert
        exists.ShouldBeTrue($"Expected a feature-owned file at {expectedPath}.");
    }
}
