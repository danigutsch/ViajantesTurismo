namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>
/// Allows a change of gallery photos. The change is saved only while every listed tour keeps the publication that the
/// permission check saw.
/// </summary>
/// <param name="CanPublish">Whether the caller has the Catalog publication permission.</param>
/// <param name="Tours">The tours whose publication must not change before the save.</param>
public sealed record GalleryEditPermit(bool CanPublish, IReadOnlyList<ObservedTourPublication> Tours)
{
    /// <summary>Gets the permit of a publisher or of a system step, which does not depend on the publication of a tour.</summary>
    public static GalleryEditPermit Unrestricted { get; } = new(CanPublish: true, []);
}
