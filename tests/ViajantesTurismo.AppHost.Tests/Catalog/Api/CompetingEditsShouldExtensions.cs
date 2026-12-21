using System.Net;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Api;

/// <summary>Assertions on two competing edits.</summary>
internal static class CompetingEditsShouldExtensions
{
    /// <summary>Asserts that one edit succeeded and that the other was refused with the given status and problem code.</summary>
    public static void ShouldHaveOneWinner(this CompetingEdits edits, HttpStatusCode refusal, string code)
    {
        edits.Won.StatusCode.ShouldBe(HttpStatusCode.OK);
        edits.Lost.StatusCode.ShouldBe(refusal);
        edits.Problem.GetProperty("code").GetString().ShouldBe(code);
    }
}
