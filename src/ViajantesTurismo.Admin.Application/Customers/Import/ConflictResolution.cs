namespace ViajantesTurismo.Admin.Application.Customers.Import;

/// <summary>The decision to apply when an imported row conflicts with another customer.</summary>
internal enum ConflictResolution
{
    /// <summary>Keeps the other customer and does not import the row.</summary>
    Keep,

    /// <summary>Imports the row, which overwrites a stored customer with the same email.</summary>
    Overwrite,
}
