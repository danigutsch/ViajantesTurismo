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
}
