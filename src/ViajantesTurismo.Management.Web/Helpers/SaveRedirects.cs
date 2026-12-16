using SharedKernel.Blazor;

namespace ViajantesTurismo.Management.Web.Helpers;

/// <summary>Creates the redirect that an edit page announces after a save.</summary>
internal static class SaveRedirects
{
    /// <summary>How long the page announces the redirect before it leaves.</summary>
    internal static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);

    /// <summary>Creates a redirect that waits for <see cref="Delay"/>. Staff can cancel it, and closing the page ends it.</summary>
    public static PendingRedirect Create() => new(Delay);
}
