namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Server error text carrying markup, a stack trace and an oversized tail.</summary>
internal static class HostileServerText
{
    /// <summary>The text a compromised or careless server might answer with.</summary>
    public static string Create() =>
        "<script>alert(1)</script> at Server.Internal.Handler() in /src/Secret.cs:line 42 " + new string('x', 5000);

    /// <summary>Asserts neither the script nor the source file name of the text reached the page.</summary>
    public static void ShouldNotShowHostileServerText<TComponent>(this IRenderedComponent<TComponent> cut)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
    {
        cut.Markup.ShouldNotContain("alert(1)", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Secret.cs", StringComparison.Ordinal);
    }
}
