namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Initialization;

/// <summary>Assertions on the counted development data.</summary>
internal static class DevelopmentDataCountsShouldExtensions
{
    /// <summary>Asserts that the database holds the complete development data once: 5 tours, 15 customers, 10 bookings and 5 outbox messages.</summary>
    public static void ShouldHaveStoredTheDevelopmentData(this DevelopmentDataCounts counts)
    {
        counts.Tours.ShouldBe(5);
        counts.Customers.ShouldBe(15);
        counts.Bookings.ShouldBe(10);
        counts.Outbox.ShouldBe(5);
    }

    /// <summary>Asserts that the database holds no tours, customers, bookings or outbox messages.</summary>
    public static void ShouldHaveStoredNothing(this DevelopmentDataCounts counts)
    {
        counts.Tours.ShouldBe(0);
        counts.Customers.ShouldBe(0);
        counts.Bookings.ShouldBe(0);
        counts.Outbox.ShouldBe(0);
    }
}
