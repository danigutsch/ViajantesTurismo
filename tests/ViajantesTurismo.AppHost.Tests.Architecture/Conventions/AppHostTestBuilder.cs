using Aspire.Hosting;
using Aspire.Hosting.Dotnet;
using Microsoft.Extensions.Configuration;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>
/// Creates model builders that resolve application project paths from the repository's AppHost directory.
/// </summary>
internal static class AppHostTestBuilder
{
    /// <summary>The command-line arguments that make the AppHost publish a manifest.</summary>
    public static readonly string[] PublishArguments = ["--operation", "publish", "--publisher", "manifest"];

    /// <summary>Creates a run-mode builder with AppHost configuration values, as <c>AppHostLaunch.Configuration</c> passes them.</summary>
    public static IDistributedApplicationBuilder Create(IReadOnlyDictionary<string, string?>? configuration = null) =>
        CreateWithArguments([], configuration);

    /// <summary>Creates a publish-mode builder with AppHost configuration values.</summary>
    public static IDistributedApplicationBuilder CreatePublish(IReadOnlyDictionary<string, string?>? configuration = null) =>
        CreateWithArguments(PublishArguments, configuration);

    /// <summary>Creates a builder started with the given command-line arguments.</summary>
    public static IDistributedApplicationBuilder CreateWithArguments(
        string[] arguments,
        IReadOnlyDictionary<string, string?>? configuration = null)
    {
        var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions
        {
            Args = arguments,
            ProjectDirectory = Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), "src", "ViajantesTurismo.AppHost"),
        });
        builder.Configuration.AddInMemoryCollection(configuration ?? new Dictionary<string, string?>());
        return builder;
    }

    /// <summary>Finds the project resource with the given name.</summary>
    public static DotnetProjectResource Project(IDistributedApplicationBuilder builder, string name) =>
        builder.Resources.OfType<DotnetProjectResource>().Single(project => string.Equals(project.Name, name, StringComparison.Ordinal));
}
