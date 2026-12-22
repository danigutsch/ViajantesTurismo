namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Assertions over services resolved from a <see cref="CatalogInfrastructureScenario" />.</summary>
internal static class ResolvedServiceShouldExtensions
{
    /// <summary>Asserts the service resolved and returns it.</summary>
    public static TService ShouldBeRegistered<TService>(this TService? service)
        where TService : class
    {
        return service.ShouldNotBeNull();
    }

    /// <summary>Asserts exactly one registered item is of the implementation type and returns it.</summary>
    public static TImplementation ShouldIncludeExactlyOne<TService, TImplementation>(this IEnumerable<TService> services)
        where TService : notnull
    {
        var service = services.ShouldHaveSingleItem(item => item?.GetType() == typeof(TImplementation));
        return service.ShouldBeOfType<TImplementation>();
    }
}
