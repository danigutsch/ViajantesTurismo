using static ViajantesTurismo.ArchitectureTests.Conventions.AdminTestArchitectureGuardTestsHelpers;

namespace ViajantesTurismo.ArchitectureTests.Conventions;

public sealed class InternalsVisibleToTests
{
    [Fact]
    public void Production_projects_grant_internals_only_to_test_projects()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var files = Directory.EnumerateFiles(Path.Combine(root, "src"), "*", SearchOption.AllDirectories)
            .Where(path => InternalsVisibleToPolicy.Covers(path) && !IsGeneratedTestPath(path))
            .ToArray();

        // Act
        var violations = files
            .SelectMany(path => InternalsVisibleToPolicy.Inspect(Path.GetRelativePath(root, path).Replace('\\', '/'), File.ReadAllText(path)))
            .ToArray();

        // Assert
        files.ShouldNotBeEmpty();
        violations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("src/A/A.csproj", """<Project><ItemGroup><InternalsVisibleTo Include="A.Infrastructure" /></ItemGroup></Project>""", "A.Infrastructure")]
    [InlineData("src/A/A.csproj", """<Project><ItemGroup><InternalsVisibleTo Include="A.UnitTests; A.Testing" /></ItemGroup></Project>""", "A.Testing")]
    [InlineData("src/A/A.csproj", """<Project><ItemGroup><InternalsVisibleTo Include="$(AssemblyName).Host" /></ItemGroup></Project>""", "$(AssemblyName).Host")]
    [InlineData("src/Directory.Build.props", """<Project><ItemGroup><AssemblyAttribute Include="System.Runtime.CompilerServices.InternalsVisibleTo"><_Parameter1>A.Api</_Parameter1></AssemblyAttribute></ItemGroup></Project>""", "A.Api")]
    [InlineData("src/A/AssemblyInfo.cs", """[assembly: InternalsVisibleTo("A.Infrastructure, PublicKey=0024")]""", "A.Infrastructure, PublicKey=0024")]
    [InlineData("src/A/AssemblyInfo.cs", """[assembly: System.Runtime.CompilerServices.InternalsVisibleToAttribute(Friends.Api)]""", "Friends.Api")]
    [InlineData("src/A/AssemblyInfo.cs", """[assembly: CLSCompliant(false), InternalsVisibleTo("A.UnitTests"), InternalsVisibleTo("A.Testing")]""", "A.Testing")]
    public void A_grant_to_another_project_is_reported_with_its_file_and_friend(string path, string content, string friend)
    {
        // Arrange

        // Act
        var violations = InternalsVisibleToPolicy.Inspect(path, content);

        // Assert
        var violation = violations.ShouldHaveSingleItem();
        violation.ShouldContain(path, StringComparison.Ordinal);
        violation.ShouldContain($"'{friend}'", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("src/A/A.csproj", """<Project><ItemGroup><InternalsVisibleTo Include="A.UnitTests" /><InternalsVisibleTo Include="A.Api.Tests.Api" /></ItemGroup></Project>""")]
    [InlineData("src/A/A.csproj", """<Project><ItemGroup><InternalsVisibleTo Include="DynamicProxyGenAssembly2" /></ItemGroup></Project>""")]
    [InlineData("src/A/AssemblyInfo.cs", """[assembly: InternalsVisibleTo("A.UnitTests")]""")]
    [InlineData("src/A/AssemblyInfo.cs", """// [assembly: InternalsVisibleTo("A.Api")]""")]
    public void A_grant_to_a_test_project_is_accepted(string path, string content)
    {
        // Arrange

        // Act
        var violations = InternalsVisibleToPolicy.Inspect(path, content);

        // Assert
        violations.ShouldBeEmpty();
    }
}
