using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Application.Tests.Unit.Api;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

public sealed class DocumentSourceVersionReaderTests
{
    [Theory]
    [InlineData(true, ResultStatus.Ok)]
    [InlineData(false, ResultStatus.NotFound)]
    [Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
    [TestScope(TestScope.Component)]
    public async Task Read_returns_unavailable_source_for_a_missing_primary_customer(
        bool persistCustomer, ResultStatus expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        var tour = EntityBuilders.BuildTour();
        var booking = await scenario.AddTourWithSingleBooking(tour, persistCustomer, ct);
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        await scenario.Save(ct);
        var reader = new DocumentSourceVersionReader(scenario.DocumentSources);

        // Act
        var source = await reader.Read(booking.Id, ct);

        // Assert
        source.Result.Status.ShouldBe(expected);
        if (!persistCustomer)
        {
            var expectedError = CustomerErrors.CustomerNotFound().ErrorDetails;
            source.Result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(expectedError?.Detail);
            source.MissingSource.ShouldBe(DocumentSourceKind.PrimaryCustomer);
            source.AuditReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        }
    }

    [Fact]
    public async Task Read_reports_a_missing_booking_as_not_found()
    {
        // Arrange
        var reader = new DocumentSourceVersionReader(new FakeQueryService(null));

        // Act
        var result = await reader.Read(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Result.Status.ShouldBe(ResultStatus.NotFound);
        result.MissingSource.ShouldBe(DocumentSourceKind.Booking);
    }

    [Theory]
    [InlineData(true, ResultStatus.Ok)]
    [InlineData(false, ResultStatus.NotFound)]
    [Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
    [TestScope(TestScope.Component)]
    public async Task Read_reports_an_unavailable_bound_companion(bool persistCompanion, ResultStatus expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        var tour = EntityBuilders.BuildTour();
        var booking = await scenario.AddTourWithDoubleBooking(tour, persistCompanion, ct);
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        await scenario.Save(ct);
        var reader = new DocumentSourceVersionReader(scenario.DocumentSources);

        // Act
        var source = await reader.Read(booking.Id, ct);

        // Assert
        source.Result.Status.ShouldBe(expected);
        if (!persistCompanion)
        {
            var expectedError = CustomerErrors.CustomerNotFound().ErrorDetails;
            source.Result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(expectedError?.Detail);
            source.MissingSource.ShouldBe(DocumentSourceKind.CompanionCustomer);
            source.AuditReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        }
    }

    [Fact]
    public async Task Read_reports_a_missing_tour_as_not_found()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var booking = DocumentSourceTestData.Booking(bookingId, Guid.CreateVersion7());
        var reader = new DocumentSourceVersionReader(new FakeQueryService(booking));

        // Act
        var result = await reader.Read(bookingId, TestContext.Current.CancellationToken);

        // Assert
        result.Result.Status.ShouldBe(ResultStatus.NotFound);
        result.MissingSource.ShouldBe(DocumentSourceKind.Tour);
    }

    [Fact]
    public async Task Read_returns_the_source_version_of_the_current_booking_and_tour()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var tourId = Guid.CreateVersion7();
        var booking = DocumentSourceTestData.Booking(bookingId, tourId);
        var tour = DocumentSourceTestData.Tour(tourId);
        var reader = new DocumentSourceVersionReader(new FakeQueryService(booking, tour));

        // Act
        var result = await reader.Read(bookingId, TestContext.Current.CancellationToken);

        // Assert
        result.Result.IsSuccess.ShouldBeTrue();
        result.MissingSource.ShouldBeNull();
        result.Result.Value.ShouldBe(ContractDocumentDraftFactory.CreateSourceVersion(booking, tour));
    }

    [Fact]
    public async Task Read_returns_a_different_version_when_the_booking_changes()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var tourId = Guid.CreateVersion7();
        var tour = DocumentSourceTestData.Tour(tourId);

        // Act
        var original = await new DocumentSourceVersionReader(
                new FakeQueryService(DocumentSourceTestData.Booking(bookingId, tourId), tour))
            .Read(bookingId, TestContext.Current.CancellationToken);
        var changed = await new DocumentSourceVersionReader(
                new FakeQueryService(DocumentSourceTestData.Booking(bookingId, tourId, totalPrice: 1500m), tour))
            .Read(bookingId, TestContext.Current.CancellationToken);

        // Assert
        changed.Result.Value.ShouldNotBe(original.Result.Value);
    }
}
