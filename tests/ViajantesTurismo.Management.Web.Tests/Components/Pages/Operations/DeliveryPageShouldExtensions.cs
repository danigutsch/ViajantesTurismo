using AngleSharp.Dom;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Assertions shared by the outbox and Catalog delivery pages.</summary>
internal static class DeliveryPageShouldExtensions
{
    /// <summary>Asserts that focus moved to the heading the expected number of times and nowhere else.</summary>
    public static void ShouldHaveFocused(this BunitJSInterop interop, IElement heading, int times)
    {
        var focus = interop.Invocations["Blazor._internal.domWrapper.focus"];
        focus.ShouldHaveCount(times);
        for (var index = 0; index < times; index++)
        {
            focus[index].Arguments[0].ShouldBeElementReferenceTo(heading);
        }
    }

    /// <summary>Asserts that every request only read the path, without sending a body.</summary>
    public static void ShouldAllBeBodylessReads(this IReadOnlyList<HttpRequestMessage> requests, string path)
    {
        foreach (var request in requests)
        {
            request.Method.ShouldBe(HttpMethod.Get);
            request.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe(path);
            request.Content.ShouldBeNull();
        }
    }
}
