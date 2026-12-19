using Microsoft.Extensions.DependencyInjection;
using SharedKernel.Messaging.IntegrationEvents;
using ViajantesTurismo.Admin.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>
/// Builds integration event serializers backed by the generated admin event contract for tests.
/// </summary>
internal static class GeneratedIntegrationEventSerializerTestServices
{
    /// <summary>
    /// Creates the serializer resolved from a provider with the admin integration event contract registered.
    /// </summary>
    public static IIntegrationEventSerializer CreateSerializer()
    {
        var services = new ServiceCollection();
        services.AddAdminIntegrationEventContract();

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IIntegrationEventSerializer>();
    }

    /// <summary>
    /// Creates the serializer that the Admin application registers, which keeps the payload limit of every integration event.
    /// </summary>
    public static IIntegrationEventSerializer CreateLimitedSerializer()
    {
        var services = new ServiceCollection();
        InfrastructureDependencyInjection.AddAdminTourIntegrationEventContracts(services);
        services.AddDomainEventProcessing();

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IIntegrationEventSerializer>();
    }

    /// <summary>
    /// Registers the Admin Tour contracts and the generated integration events.
    /// </summary>
    public static IServiceCollection AddAdminIntegrationEventContract(this IServiceCollection services)
    {
        InfrastructureDependencyInjection.AddAdminTourIntegrationEventContracts(services);
        services.AddGeneratedIntegrationEvents();

        return services;
    }
}
