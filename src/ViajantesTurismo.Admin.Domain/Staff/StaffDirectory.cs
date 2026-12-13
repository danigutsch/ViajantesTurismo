using SharedKernel.Domain;

namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>The one staff directory of the company, whose members define the active staff.</summary>
/// <remarks>
/// A decision about a member depends on the other members: the last active member cannot be deactivated, and only an empty directory gets an
/// initial member. All members therefore share the version of the directory, and of two concurrent changes only one is stored.
/// </remarks>
public sealed class StaffDirectory : IEntity<Guid>
{
    /// <summary>The identifier of the directory, which is the same in every installation.</summary>
    public static readonly Guid DirectoryId = Guid.Parse("01938a6e-0000-7000-8000-000000000001");

    private StaffDirectory()
    {
    }

    /// <summary>Gets the identifier of the directory.</summary>
    public Guid Id { get; private init; } = DirectoryId;

    /// <summary>Version of the directory, which every stored change of a member raises.</summary>
    /// <remarks>The save raises it, so a method of a member never does.</remarks>
    public long Version { get; private set; } = 1;

    /// <summary>Creates the directory, before its first member is registered.</summary>
    /// <returns>The directory.</returns>
    public static StaffDirectory Create() => new();
}
