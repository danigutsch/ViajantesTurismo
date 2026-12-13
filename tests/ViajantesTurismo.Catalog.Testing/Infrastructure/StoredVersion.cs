namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

/// <summary>Raises the version of a record in a store that keeps it in memory, as the save of the database store does.</summary>
internal static class StoredVersion
{
    /// <summary>Raises the version of a record that the store already holds.</summary>
    /// <param name="record">The changed record.</param>
    /// <typeparam name="TRecord">The type of the record.</typeparam>
    public static void Raise<TRecord>(TRecord record)
        where TRecord : class
    {
        ArgumentNullException.ThrowIfNull(record);

        var version = typeof(TRecord).GetProperty("Version") ?? throw new InvalidOperationException($"{typeof(TRecord).Name} has no version.");
        version.SetValue(record, version.GetValue(record) is long current ? current + 1 : 1);
    }
}
