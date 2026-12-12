namespace ViajantesTurismo.Admin.Application;

/// <summary>A tour or a customer as it was read, with the version that the next edit must name.</summary>
/// <param name="Value">The representation that the caller receives.</param>
/// <param name="Version">The stored version of the record.</param>
/// <typeparam name="T">The representation type.</typeparam>
public sealed record Versioned<T>(T Value, long Version)
    where T : class;
