namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Assertions on where the error summary moved focus.</summary>
internal static class ErrorSummaryFocusAssertions
{
    /// <summary>Asserts the page asked the browser to move focus, as it does when it shows its error summary.</summary>
    public static void ShouldHaveMovedFocus(this BunitJSInterop interop)
    {
        interop.Invocations.ShouldContain(invocation => invocation.Identifier == "Blazor._internal.domWrapper.focus");
    }
}
