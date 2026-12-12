using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
public sealed class MessagingConsumerContractTests
{
    [Fact]
    public void The_published_consumer_filter_names_the_transport_consumer_the_admin_database_hosts()
    {
        // Arrange
        const string published = ContractConstants.CatalogDeliveryConsumer;

        // Act
        const string hosted = IntegrationEventConsumerNames.Catalog;

        // Assert
        published.ShouldBe(hosted);
    }
}
