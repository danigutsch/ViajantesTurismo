using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Messaging;

/// <summary>Assertions on the audit rows that <see cref="MessagingControlPostgreSqlScenario"/> reads.</summary>
internal static class MessagingControlAuditShouldExtensions
{
    /// <summary>Asserts that exactly one audit row exists, for the request and action, recorded by the scenario's operator with its reason.</summary>
    public static void ShouldHaveSingleAudit(
        this IReadOnlyList<(Guid RequestId, string Action, string ActorId, string Reason)> audits,
        Guid requestId,
        MessagingControlAction action) =>
        audits.ShouldHaveSingleItem().ShouldBe((
            requestId,
            action.ToString(),
            MessagingControlPostgreSqlScenario.ActorId,
            MessagingControlPostgreSqlScenario.Reason));
}
