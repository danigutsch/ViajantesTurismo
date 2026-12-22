namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>What staff type into the new tour form. The defaults make a tour that the page accepts.</summary>
internal sealed record TourFormValues
{
    /// <summary>The tour code.</summary>
    public string Identifier { get; init; } = "CUBA2024";

    /// <summary>The tour name.</summary>
    public string Name { get; init; } = "Cuba Adventure";

    /// <summary>The base price.</summary>
    public string Price { get; init; } = "1500";

    /// <summary>The single room supplement.</summary>
    public string SingleRoomSupplement { get; init; } = "200";

    /// <summary>The regular bike price.</summary>
    public string RegularBikePrice { get; init; } = "50";

    /// <summary>The e-bike price.</summary>
    public string EBikePrice { get; init; } = "100";

    /// <summary>The included services, one per line.</summary>
    public string Services { get; init; } = "Hotel";

    /// <summary>The minimum number of customers.</summary>
    public string MinCustomers { get; init; } = "5";

    /// <summary>The maximum number of customers.</summary>
    public string MaxCustomers { get; init; } = "15";
}
