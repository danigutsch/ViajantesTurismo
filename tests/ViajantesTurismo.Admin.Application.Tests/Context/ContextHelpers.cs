namespace ViajantesTurismo.Admin.Application.Tests.Context;

/// <summary>
/// Helper methods for setting up test data shared by steps.
/// </summary>
public static class ContextHelpers
{
    /// <summary>
    /// Maps a scenario customer number to a stable, deterministic customer id.
    /// </summary>
    public static Guid CustomerGuid(int scenarioId) => new(scenarioId, 0, 0, new byte[8]);
}
