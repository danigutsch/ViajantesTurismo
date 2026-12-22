namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Initialization;

/// <summary>The stored development data as counted straight from the database.</summary>
/// <param name="Tours">Number of stored tours.</param>
/// <param name="Customers">Number of stored customers.</param>
/// <param name="Bookings">Number of stored bookings.</param>
/// <param name="Outbox">Number of stored outbox messages.</param>
internal readonly record struct DevelopmentDataCounts(int Tours, int Customers, int Bookings, int Outbox);
