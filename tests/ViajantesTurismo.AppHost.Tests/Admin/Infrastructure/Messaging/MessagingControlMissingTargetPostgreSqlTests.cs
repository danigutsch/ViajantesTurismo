using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Messaging;

/// <summary>Verifies the messaging controls when the named event has nothing to act on.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class MessagingControlMissingTargetPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData(MessagingControlAction.RequeueCatalogDelivery, "No unfinished Catalog delivery matches this event.")]
    [InlineData(MessagingControlAction.ExportDiagnostics, "No retained outbox message or unfinished Catalog delivery matches this event.")]
    [InlineData((MessagingControlAction)999, "The messaging control was not found.")]
    public async Task A_control_for_an_event_with_no_retained_message_or_delivery_is_not_found(MessagingControlAction action, string expectedDetail)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var eventId = Guid.CreateVersion7().ToString();

        // Act
        var result = await scenario.Apply(action, eventId, Guid.CreateVersion7(), ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(expectedDetail);
    }
}
