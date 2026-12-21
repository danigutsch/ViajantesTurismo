using System.Text.Json;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Api;

/// <summary>The answers to two edits that reached the database at the same moment.</summary>
/// <param name="Won">The successful response, or the second response when neither succeeded.</param>
/// <param name="Lost">The other response.</param>
/// <param name="FirstWon">Whether the first edit succeeded.</param>
/// <param name="Problem">The problem details of <paramref name="Lost" />.</param>
internal sealed record CompetingEdits(HttpResponseMessage Won, HttpResponseMessage Lost, bool FirstWon, JsonElement Problem) : IDisposable
{
    /// <inheritdoc />
    public void Dispose()
    {
        Won.Dispose();
        Lost.Dispose();
    }
}
