using System.Text.Json.Serialization;
using SharedKernel.Messaging.IntegrationEvents;
using ViajantesTurismo.AppHost.Tests.Architecture.Infrastructure;
using static ViajantesTurismo.AppHost.Tests.Architecture.Conventions.NamingConventionTestsHelpers;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

public sealed partial class NamingConventionTests
{
    private static readonly string[] SolutionRootNamespaces =
    [
        ArchitectureProvider.Namespaces.Domain,
        ArchitectureProvider.Namespaces.Application,
        ArchitectureProvider.Namespaces.Infrastructure,
        ArchitectureProvider.Namespaces.Api,
        ArchitectureProvider.Namespaces.Contracts
    ];

    [Fact]
    public void Interfaces_should_start_with_i()
    {
        var offendingTypes = ArchitectureProvider.Assemblies
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type.IsInterface && IsWithinSolution(type.Namespace, SolutionRootNamespaces))
            .Where(type => !type.Name.StartsWith('I', StringComparison.Ordinal))
            .ToArray();

        var areDifferent = offendingTypes.Length != 0;
        areDifferent.ShouldBeFalse(
            $"Expected all interfaces to start with 'I', but found: {string.Join(", ", offendingTypes.Select(t => t.FullName))}");
    }

    [Fact]
    public void ContractDtos_should_end_with_DTO()
    {
        const string contractNamespace = ArchitectureProvider.Namespaces.Contracts;
        var offendingTypes = ArchitectureProvider.Assemblies
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type.Namespace is not null && type.Namespace.StartsWith(contractNamespace, StringComparison.Ordinal))
            .Where(type => type.IsClass)
            .Where(type => !IsStaticClass(type))
            .Where(type => !typeof(Attribute).IsAssignableFrom(type))
            .Where(type => !typeof(IIntegrationEvent).IsAssignableFrom(type))
            .Where(type => !typeof(JsonSerializerContext).IsAssignableFrom(type))
            .Where(type => !type.Name.EndsWith("ApiClient", StringComparison.Ordinal))
            .Where(type => !type.Name.EndsWith("Dto", StringComparison.Ordinal))
            .ToArray();

        var areDifferent1 = offendingTypes.Length != 0;
        areDifferent1.ShouldBeFalse(
            $"Expected contract types to end with 'Dto', but found: {string.Join(", ", offendingTypes.Select(t => t.FullName))}");
    }

    [Fact]
    public void TestClasses_should_end_with_tests()
    {
        var testsAssembly = typeof(NamingConventionTests).Assembly;
        var offendingTypes = testsAssembly.GetExportedTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(type => !type.Name.EndsWith("Tests", StringComparison.Ordinal))
            .ToArray();

        var areDifferent2 = offendingTypes.Length != 0;
        areDifferent2.ShouldBeFalse(
            $"Expected architecture test classes to end with 'Tests', but found: {string.Join(", ", offendingTypes.Select(t => t.FullName))}");
    }

    [Fact]
    public void XUnit_test_methods_should_follow_underscore_naming_convention()
    {
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var offendingMethods = Directory
            .GetFiles(Path.Combine(repositoryRoot, "tests"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !IsGeneratedTestPath(path))
            .SelectMany(path => FindOffendingXunitMethods(repositoryRoot, path))
            .ToArray();

        var areDifferent3 = offendingMethods.Length != 0;
        areDifferent3.ShouldBeFalse(
            $"Expected xUnit test methods to follow the underscore naming convention, but found:{Environment.NewLine}{string.Join(Environment.NewLine, offendingMethods)}");
    }

    [Fact]
    public void XUnit_method_scanner_resumes_after_single_line_raw_string_literal()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var fixturePath = Path.Combine(
            repositoryRoot,
            "tests",
            "ViajantesTurismo.AppHost.Tests.Architecture",
            "Conventions",
            "Fixtures",
            "SingleLineRawStringLiteral.txt");
        const string expected =
            "tests/ViajantesTurismo.AppHost.Tests.Architecture/Conventions/Fixtures/SingleLineRawStringLiteral.txt:L8 InvalidName";

        // Act
        var offendingMethods = FindOffendingXunitMethods(repositoryRoot, fixturePath);

        // Assert
        offendingMethods.ShouldHaveSingleItem().ShouldBe(expected);
    }

    [Fact]
    public void XUnit_method_scanner_resolves_aliases_without_matching_unrelated_attributes()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var fixturePath = Path.Combine(
            repositoryRoot,
            "tests",
            "ViajantesTurismo.AppHost.Tests.Architecture",
            "Conventions",
            "Fixtures",
            "XunitAttributeAliases.txt");
        const string expected =
            "tests/ViajantesTurismo.AppHost.Tests.Architecture/Conventions/Fixtures/XunitAttributeAliases.txt:L8 AliasInvalidName";

        // Act
        var offendingMethods = FindOffendingXunitMethods(repositoryRoot, fixturePath);

        // Assert
        offendingMethods.ShouldHaveSingleItem().ShouldBe(expected);
    }

    [Fact]
    public void Behavior_feature_files_should_use_kebab_case()
    {
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var behaviorSpecsRoot = Path.Combine(
            repositoryRoot,
            "tests",
            "ViajantesTurismo.Admin.Application.Tests",
            "specs");

        var offendingFiles = Directory
            .GetFiles(behaviorSpecsRoot, "*.feature", SearchOption.AllDirectories)
            .Where(path => !IsGeneratedTestPath(path))
            .Select(path => Path.GetRelativePath(repositoryRoot, path).Replace('\\', '/'))
            .Where(relativePath =>
            {
                var fileName = Path.GetFileName(relativePath);
                return !KebabCaseFeatureFileRegex().IsMatch(fileName);
            })
            .ToArray();

        var areDifferent4 = offendingFiles.Length != 0;
        areDifferent4.ShouldBeFalse(
            $"Expected behavior feature files to use kebab-case, but found:{Environment.NewLine}{string.Join(Environment.NewLine, offendingFiles)}");
    }

    [Fact]
    public void Mediator_tests_should_not_invoke_methods_inside_simple_assertions()
    {
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var mediatorTestsRoot = Path.Combine(repositoryRoot, "tests");
        var offendingAssertions = Directory
            .GetFiles(mediatorTestsRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => path.Contains("SharedKernel.Mediator", StringComparison.Ordinal))
            .Where(path => !IsGeneratedTestPath(path))
            .SelectMany(path => FindOffendingAssertionMethodCalls(repositoryRoot, path))
            .ToArray();

        var areDifferent5 = offendingAssertions.Length != 0;
        areDifferent5.ShouldBeFalse(
            $"Expected mediator tests to assign method-call results to locals before simple assertions, but found:{Environment.NewLine}{string.Join(Environment.NewLine, offendingAssertions)}");
    }

}
