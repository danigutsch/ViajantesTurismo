using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using SharedKernel.IntegrationTesting;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Assertions on the AppHost application model.</summary>
internal static class AppHostModelShouldExtensions
{
    /// <summary>Asserts that the resource waits for every named resource.</summary>
    public static void ShouldWaitFor(this IResource resource, params string[] names)
    {
        var waitedFor = AppHostModel.WaitedFor(resource);
        foreach (var name in names)
        {
            waitedFor.ShouldContain(name);
        }
    }

    /// <summary>Asserts that the environment's connection string of that name references the resource of the same name.</summary>
    public static void ShouldConnectTo<TValue>(this IReadOnlyDictionary<string, TValue> environment, string name)
        where TValue : notnull =>
        AppHostModel.ConnectionResource(environment[$"ConnectionStrings__{name}"]).Name.ShouldBe(name);

    /// <summary>Asserts that no resource of the model runs from a container image.</summary>
    public static void ShouldStartNoContainer(this IDistributedApplicationBuilder builder) =>
        builder.Resources.Where(static resource => resource.Annotations.OfType<ContainerImageAnnotation>().Any()).ShouldBeEmpty();
}
