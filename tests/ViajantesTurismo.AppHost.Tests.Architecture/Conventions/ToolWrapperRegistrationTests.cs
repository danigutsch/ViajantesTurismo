using System.Xml.Linq;
using static ViajantesTurismo.AppHost.Tests.Architecture.Conventions.AdminTestArchitectureGuardTestsHelpers;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

public sealed class ToolWrapperRegistrationTests
{
    [Fact]
    public void Every_repository_tool_enables_the_thin_wrapper_analyzer()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var projects = Directory.GetFiles(Path.Combine(root, "scripts"), "*.Tool.csproj", SearchOption.AllDirectories);

        // Act
        var diagnostics = projects
            .Where(project => !IsGeneratedTestPath(project))
            .SelectMany(project => ToolWrapperRegistrationPolicy.Inspect(root, project, XDocument.Load(project)))
            .ToArray();

        // Assert
        projects.ShouldNotBeEmpty();
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.Documentation" />""", "must opt in to SKCLI001 and SKCLI002")]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.CommandLine.Analyzers" />""", "PrivateAssets=all")]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.CommandLine.Analyzers" PrivateAssets="compile" />""", "PrivateAssets=all")]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.CommandLine.Analyzers" PrivateAssets="all" ExcludeAssets="analyzers" />""", "analyzer assets")]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.CommandLine.Analyzers" PrivateAssets="all" ExcludeAssets="all" />""", "analyzer assets")]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.CommandLine.Analyzers" PrivateAssets="all"><IncludeAssets>compile</IncludeAssets></PackageReference>""", "analyzer assets")]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.CommandLine.Analyzers" PrivateAssets="all" /><PackageReference Remove="PandaBear.SharedKernel.CommandLine.Analyzers" />""", "must not remove")]
    public void A_broken_registration_has_an_actionable_diagnostic(string items, string expectedMessage)
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var path = Path.Combine(root, "scripts", "Example.Tool", "Example.Tool.csproj");
        var project = XDocument.Parse($"""<Project Sdk="Microsoft.NET.Sdk"><ItemGroup>{items}</ItemGroup></Project>""");

        // Act
        var diagnostics = ToolWrapperRegistrationPolicy.Inspect(root, path, project);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.ShouldContain("scripts/Example.Tool/Example.Tool.csproj", StringComparison.Ordinal);
        diagnostic.ShouldContain(expectedMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.CommandLine.Analyzers" PrivateAssets="all" />""")]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.CommandLine.Analyzers"><PrivateAssets>all</PrivateAssets><IncludeAssets>analyzers; build</IncludeAssets></PackageReference>""")]
    public void A_private_analyzer_package_reference_is_a_complete_registration(string items)
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var path = Path.Combine(root, "scripts", "Example.Tool", "Example.Tool.csproj");
        var project = XDocument.Parse($"""<Project Sdk="Microsoft.NET.Sdk"><ItemGroup>{items}</ItemGroup></Project>""");

        // Act
        var diagnostics = ToolWrapperRegistrationPolicy.Inspect(root, path, project);

        // Assert
        diagnostics.ShouldBeEmpty();
    }
}
