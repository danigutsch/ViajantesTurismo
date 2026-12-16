using Aspire.Hosting.Dotnet;
using SharedKernel.AspNetCore;

namespace ViajantesTurismo.AppHost;

/// <summary>
/// Adds development project resources with random local endpoints.
/// </summary>
internal static class DevelopmentProjectResourceExtensions
{
    private const string DevelopmentEnvironment = "Development";
    private const string ContainerImageTagConfigurationKey = "VT_ASPIRE_CONTAINER_IMAGE_TAG";
    private const string ContainerRegistryConfigurationKey = "VT_ASPIRE_CONTAINER_REGISTRY";
    private const string DeploymentVersionConfigurationKey = "VT_ASPIRE_DEPLOYMENT_VERSION";
    private const string SourceRevisionConfigurationKey = "VT_ASPIRE_SOURCE_REVISION";
    private const string DeploymentVersionEnvironmentVariable = "VT_DEPLOYMENT_VERSION";
    private const string SourceRevisionEnvironmentVariable = "VT_SOURCE_REVISION";

    /// <summary>
    /// Adds an ASP.NET Core project without launch profile endpoints. It runs in the AppHost's environment and has a health check on
    /// <c>/health</c>, which the SharedKernel service defaults map in every environment.
    /// </summary>
    /// <param name="builder">The distributed application builder.</param>
    /// <param name="name">The Aspire resource name.</param>
    /// <param name="projectPath">The project file relative to the AppHost.</param>
    /// <returns>The configured project resource.</returns>
    public static IResourceBuilder<DotnetProjectResource> AddDevelopmentAspNetCoreProject(
        this IDistributedApplicationBuilder builder,
        string name,
        string projectPath)
    {
        return builder.AddDotnetProject(name, projectPath, static options => options.ExcludeLaunchProfile = true)
            .WithReleasePublishing(ConfigureReleasePublishing)
            .WithHttpEndpoint()
            .WithHttpsEndpoint()
            .WithHttpHealthCheckInAppHostEnvironment()
            .WithHttpMaintenanceWhenConfigured();
    }

    /// <summary>
    /// Adds a .NET project without launch profile endpoints.
    /// </summary>
    /// <param name="builder">The distributed application builder.</param>
    /// <param name="name">The Aspire resource name.</param>
    /// <param name="projectPath">The project file relative to the AppHost.</param>
    /// <returns>The configured project resource.</returns>
    public static IResourceBuilder<DotnetProjectResource> AddDevelopmentDotNetProject(
        this IDistributedApplicationBuilder builder,
        string name,
        string projectPath)
    {
        var project = builder.AddDotnetProject(name, projectPath, static options => options.ExcludeLaunchProfile = true);
        if (builder.ExecutionContext.IsRunMode)
        {
            project.WithEnvironment(HostEnvironmentVariableNames.DotNetEnvironment, DevelopmentEnvironment);
        }

        return project.WithReleasePublishing(ConfigureReleasePublishing);
    }

    private static void ConfigureReleasePublishing(ReleasePublishingOptions options)
    {
        options.ImageTagKey = ContainerImageTagConfigurationKey;
        options.RegistryKey = ContainerRegistryConfigurationKey;
        options.DeploymentVersionKey = DeploymentVersionConfigurationKey;
        options.SourceRevisionKey = SourceRevisionConfigurationKey;
        options.DeploymentVersionVariable = DeploymentVersionEnvironmentVariable;
        options.SourceRevisionVariable = SourceRevisionEnvironmentVariable;
    }
}
