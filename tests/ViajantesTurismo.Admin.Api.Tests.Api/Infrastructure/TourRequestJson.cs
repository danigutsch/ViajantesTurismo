using System.Text;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure;

/// <summary>Builds raw create-tour request bodies so tests can send currency values the typed contract cannot express.</summary>
internal static class TourRequestJson
{
    /// <summary>Creates a JSON request body whose currency is the given raw JSON token.</summary>
    public static StringContent WithCurrency(string currencyJson) => new(
        $$"""
        {"id":"01980000-0000-7000-8000-000000000001","identifier":"currency-tour","name":"Currency tour","startDate":"2030-01-01","endDate":"2030-01-08","price":1000,"singleRoomSupplementPrice":10,"regularBikePrice":10,"eBikePrice":10,"currency":{{currencyJson}},"includedServices":["Hotel"],"minCustomers":1,"maxCustomers":4}
        """,
        Encoding.UTF8,
        "application/json");
}
