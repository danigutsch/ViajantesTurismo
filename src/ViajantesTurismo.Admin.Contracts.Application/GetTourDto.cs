using System.Text.Json.Serialization;
using SharedKernel.BuildingBlocks;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>
/// Data Transfer Object representing a tour with all its details.
/// Used for retrieving tour information in the Admin API.
/// </summary>
public sealed record GetTourDto
{
    /// <summary>Gets navigation links supplied by the Admin HTTP API.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<HypermediaLink>? Links
    {
        get; init;
    }

    /// <summary>
    /// Unique identifier of the tour.
    /// </summary>
    public required Guid Id
    {
        get; init;
    }

    /// <summary>
    /// External or business identifier for the tour.
    /// </summary>
    public required string Identifier
    {
        get; init;
    }

    /// <summary>
    /// Name of the tour.
    /// </summary>
    public required string Name
    {
        get; init;
    }

    /// <summary>
    /// Start date of the tour.
    /// </summary>
    public required DateOnly StartDate
    {
        get; init;
    }

    /// <summary>
    /// End date of the tour.
    /// </summary>
    public required DateOnly EndDate
    {
        get; init;
    }

    /// <summary>
    /// Base price for double occupancy (not per person).
    /// </summary>
    public required decimal Price
    {
        get; init;
    }

    /// <summary>
    /// Supplement price for single room occupancy (solo traveler surcharge).
    /// </summary>
    public required decimal SingleRoomSupplementPrice
    {
        get; init;
    }

    /// <summary>
    /// Price for renting a regular bike.
    /// </summary>
    public required decimal RegularBikePrice
    {
        get; init;
    }

    /// <summary>
    /// Price for renting an e-bike.
    /// </summary>
    public required decimal EBikePrice
    {
        get; init;
    }

    /// <summary>
    /// The ISO 4217 code of the currency for the tour prices.
    /// </summary>
    public required string Currency
    {
        get; init;
    }

    /// <summary>
    /// List of services included in the tour.
    /// </summary>
    public required ICollection<string> IncludedServices
    {
        get; init;
    }

    /// <summary>
    /// Minimum number of customers required for the tour to proceed.
    /// </summary>
    public required int MinCustomers
    {
        get; init;
    }

    /// <summary>
    /// Maximum number of customers allowed on the tour.
    /// </summary>
    public required int MaxCustomers
    {
        get; init;
    }

    /// <summary>
    /// Current count of customers across all confirmed and completed bookings (principals and companions).
    /// </summary>
    public required int CurrentCustomerCount
    {
        get; init;
    }

    /// <summary>
    /// Whether the tour has a booking in any status, so that its identifier and currency can no longer change.
    /// </summary>
    public bool HasBookings
    {
        get; init;
    }

    /// <summary>
    /// Number of spots still available, as calculated by the tour aggregate.
    /// </summary>
    public int AvailableSpots
    {
        get; init;
    }

    /// <summary>
    /// Whether the tour has reached its maximum capacity, as decided by the tour aggregate.
    /// </summary>
    public bool IsFullyBooked
    {
        get; init;
    }

    /// <summary>
    /// Whether the tour has reached its minimum capacity, as decided by the tour aggregate.
    /// </summary>
    public bool IsAtMinimumCapacity
    {
        get; init;
    }
}
