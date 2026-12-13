using Microsoft.EntityFrameworkCore;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Initialization;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, TestTraits.DatabaseInitializationCapability)]
[TestScope(TestScope.Integration)]
public sealed class DevelopmentDataResumptionPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IAsyncLifetime, IClassFixture<PostgreSqlTestServerFixture>
{
    private DevelopmentDataInitializationPostgreSqlScenario? scenario;

    private DevelopmentDataInitializationPostgreSqlScenario Scenario =>
        scenario ?? throw new InvalidOperationException("Test scenario is not initialized.");

    public async ValueTask InitializeAsync()
    {
        scenario = await DevelopmentDataInitializationPostgreSqlScenario.Create(
            fixture,
            TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        var currentScenario = scenario;
        scenario = null;

        if (currentScenario is not null)
        {
            await currentScenario.DisposeAsync();
        }
    }

    [Fact]
    public async Task Initialization_resumes_from_baseline_tours_and_customers_that_have_no_bookings_yet()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Scenario.Initialize(ct);
        var completed = await Scenario.CountBookingsByStatus(ct);
        await Scenario.DeleteBookings(ct);

        // Act
        await Scenario.Initialize(ct);

        // Assert
        var counts = await Scenario.CountData(ct);
        counts.Tours.ShouldBe(5);
        counts.Customers.ShouldBe(15);
        counts.Bookings.ShouldBe(10);
        var resumed = await Scenario.CountBookingsByStatus(ct);
        resumed.OrderBy(pair => pair.Key).ShouldBe(completed.OrderBy(pair => pair.Key));
    }

    [Theory]
    [InlineData("CustomerPersonalInfo", "\"FirstName\" = 'Changed'")]
    [InlineData("CustomerPersonalInfo", "\"LastName\" = 'Changed'")]
    [InlineData("CustomerPersonalInfo", "\"Gender\" = 'Changed'")]
    [InlineData("CustomerPersonalInfo", "\"BirthDate\" = \"BirthDate\" + 1")]
    [InlineData("CustomerPersonalInfo", "\"Nationality\" = 'Changed'")]
    [InlineData("CustomerPersonalInfo", "\"Occupation\" = 'Changed'")]
    [InlineData("CustomerIdentificationInfo", "\"IdNationality\" = 'Changed'")]
    [InlineData("CustomerContactInfo", "\"Email\" = 'changed.customer@example.test'")]
    [InlineData("CustomerContactInfo", "\"Mobile\" = '+10000000000'")]
    [InlineData("CustomerContactInfo", "\"Instagram\" = 'changed'")]
    [InlineData("CustomerContactInfo", "\"Facebook\" = 'changed'")]
    [InlineData("CustomerAddress", "\"Street\" = 'Changed'")]
    [InlineData("CustomerAddress", "\"Complement\" = 'Changed'")]
    [InlineData("CustomerAddress", "\"Neighborhood\" = 'Changed'")]
    [InlineData("CustomerAddress", "\"PostalCode\" = 'Changed'")]
    [InlineData("CustomerAddress", "\"City\" = 'Changed'")]
    [InlineData("CustomerAddress", "\"State\" = 'Changed'")]
    [InlineData("CustomerAddress", "\"Country\" = CASE WHEN \"Country\" = 'PT' THEN 'ES' ELSE 'PT' END")]
    [InlineData("CustomerPhysicalInfo", "\"WeightKg\" = \"WeightKg\" + 1")]
    [InlineData("CustomerPhysicalInfo", "\"HeightCentimeters\" = \"HeightCentimeters\" + 1")]
    [InlineData("CustomerPhysicalInfo", "\"BikeType\" = CASE WHEN \"BikeType\" = 1 THEN 2 ELSE 1 END")]
    [InlineData("CustomerAccommodationPreferences", "\"RoomType\" = CASE WHEN \"RoomType\" = 1 THEN 2 ELSE 1 END")]
    [InlineData("CustomerAccommodationPreferences", "\"BedType\" = CASE WHEN \"BedType\" = 1 THEN 2 ELSE 1 END")]
    [InlineData("CustomerAccommodationPreferences", "\"CompanionId\" = \"CustomerId\"")]
    [InlineData("CustomerEmergencyContact", "\"Name\" = 'Changed'")]
    [InlineData("CustomerEmergencyContact", "\"Mobile\" = '+10000000000'")]
    [InlineData("CustomerMedicalInfo", "\"Allergies\" = 'Changed'")]
    [InlineData("CustomerMedicalInfo", "\"AdditionalInfo\" = 'Changed'")]
    public async Task Initialization_adds_no_bookings_when_a_baseline_customer_was_changed(string table, string assignment)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Scenario.Initialize(ct);
        await Scenario.DeleteBookings(ct);
        await Scenario.ChangeFirstBaselineCustomer(table, assignment, ct);

        // Act
        await Scenario.Initialize(ct);

        // Assert
        var counts = await Scenario.CountData(ct);
        counts.Tours.ShouldBe(5);
        counts.Customers.ShouldBe(15);
        counts.Bookings.ShouldBe(0);
    }

    [Fact]
    public async Task Initialization_completes_bookings_that_were_stored_pending()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Scenario.Initialize(ct);
        var completed = await Scenario.CountBookingsByStatus(ct);
        await Scenario.ReturnBookingsToPending(ct);

        // Act
        await Scenario.Initialize(ct);

        // Assert
        completed[BookingStatus.Confirmed].ShouldBe(6);
        completed[BookingStatus.Pending].ShouldBe(2);
        completed[BookingStatus.Completed].ShouldBe(1);
        completed[BookingStatus.Cancelled].ShouldBe(1);
        var resumed = await Scenario.CountBookingsByStatus(ct);
        resumed.OrderBy(pair => pair.Key).ShouldBe(completed.OrderBy(pair => pair.Key));
    }

    [Theory]
    [InlineData("Early bird discount applied")]
    [InlineData("Traveling together as a couple")]
    [InlineData("Pending with partial payment, awaiting full payment")]
    [InlineData("Upgraded to premium accommodation")]
    [InlineData("Excellent tour experience")]
    [InlineData("Cancelled due to personal reasons")]
    [InlineData("Special dietary requirements noted")]
    [InlineData("Interested in photography opportunities")]
    [InlineData("Solo traveler, single room supplement included")]
    [InlineData("Payment pending bank transfer")]
    public async Task Initialization_leaves_pending_bookings_alone_when_one_no_longer_matches_the_baseline(string baselineNotes)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Scenario.Initialize(ct);
        await Scenario.ReturnBookingsToPending(ct);
        await Scenario.RewriteBookingNotes(baselineNotes, ct);

        // Act
        await Scenario.Initialize(ct);

        // Assert
        var statuses = await Scenario.CountBookingsByStatus(ct);
        statuses.ShouldHaveSingleItem().ShouldBe(new KeyValuePair<BookingStatus, int>(BookingStatus.Pending, 10));
    }

    [Fact]
    public async Task Initialization_retries_once_after_a_conflicting_write_that_left_no_baseline()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var interceptor = new ConflictingSaveInterceptor(failures: 1);

        // Act
        await Scenario.Initialize(interceptor, ct);

        // Assert
        interceptor.Attempts.ShouldBe(2);
        var counts = await Scenario.CountData(ct);
        counts.Tours.ShouldBe(5);
        counts.Customers.ShouldBe(15);
        counts.Bookings.ShouldBe(10);
        counts.Outbox.ShouldBe(5);
    }

    [Fact]
    public async Task Initialization_gives_up_after_a_second_conflicting_write_and_stores_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var interceptor = new ConflictingSaveInterceptor(failures: int.MaxValue);

        // Act
        Func<Task> initialize = () => Scenario.Initialize(interceptor, ct);

        // Assert
        _ = await initialize.ShouldThrow<DbUpdateException>();
        interceptor.Attempts.ShouldBe(2);
        var counts = await Scenario.CountData(ct);
        counts.Tours.ShouldBe(0);
        counts.Customers.ShouldBe(0);
        counts.Bookings.ShouldBe(0);
        counts.Outbox.ShouldBe(0);
    }
}
