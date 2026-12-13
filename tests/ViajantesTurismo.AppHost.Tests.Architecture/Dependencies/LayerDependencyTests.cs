using ArchUnitNET.Domain;
using ArchUnitNET.xUnitV3;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.AppHost.Tests.Architecture.Infrastructure;
using ViajantesTurismo.Catalog.Domain;
using Assembly = System.Reflection.Assembly;
using CodeArchitecture = ArchUnitNET.Domain.Architecture;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static ViajantesTurismo.AppHost.Tests.Architecture.Dependencies.LayerDependencyTestsHelpers;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Dependencies;

public sealed class LayerDependencyTests
{
    private static CodeArchitecture Architecture => ArchitectureProvider.Architecture;

    private static IObjectProvider<IType> DomainTypes => TypesInNamespace(ArchitectureProvider.Namespaces.Domain, "Domain layer");

    private static IObjectProvider<IType> ApplicationTypes => TypesInNamespace(ArchitectureProvider.Namespaces.Application, "Application layer");

    private static IObjectProvider<IType> InfrastructureTypes => TypesInNamespace(ArchitectureProvider.Namespaces.Infrastructure, "Infrastructure layer");

    private static IObjectProvider<IType> ApiTypes => TypesInNamespace(ArchitectureProvider.Namespaces.Api, "API layer");

    private static IObjectProvider<IType> CatalogDomainTypes => TypesInNamespace(ArchitectureProvider.Namespaces.CatalogDomain, "Catalog domain layer");

    private static IObjectProvider<IType> CatalogApplicationTypes => TypesInNamespace(ArchitectureProvider.Namespaces.CatalogApplication, "Catalog application layer");

    private static IObjectProvider<IType> CatalogInfrastructureTypes => TypesInNamespace(ArchitectureProvider.Namespaces.CatalogInfrastructure, "Catalog infrastructure layer");

    private static IObjectProvider<IType> CatalogApiTypes => TypesInNamespace(ArchitectureProvider.Namespaces.CatalogApi, "Catalog API layer");

    [Fact]
    public void Domain_should_not_depend_on_application_infrastructure_or_API()
    {
        var rule = Types().That().Are(DomainTypes)
            .Should().NotDependOnAny(ApplicationTypes)
            .AndShould().NotDependOnAny(InfrastructureTypes)
            .AndShould().NotDependOnAny(ApiTypes)
            .Because("the domain layer must stay persistence and transport agnostic");

        ArchRuleAssert.CheckRule(Architecture, rule);
    }

    [Fact]
    public void Application_should_not_depend_on_infrastructure_or_API()
    {
        var rule = Types().That().Are(ApplicationTypes)
            .Should().NotDependOnAny(ApiTypes)
            .AndShould().NotDependOnAny(InfrastructureTypes)
            .Because("application services orchestrate domain logic and should not reference adapters");

        ArchRuleAssert.CheckRule(Architecture, rule);
    }

    [Fact]
    public void Infrastructure_should_not_depend_on_API()
    {
        var rule = Types().That().Are(InfrastructureTypes)
            .Should().NotDependOnAny(ApiTypes)
            .Because("infrastructure should expose persistence and integration adapters independently of transport");

        ArchRuleAssert.CheckRule(Architecture, rule);
    }

    [Fact]
    public void Public_web_should_not_depend_on_admin_or_management_web()
    {
        // Arrange
        var forbiddenReferences = new[]
        {
            "ViajantesTurismo.Management.Web",
            "ViajantesTurismo.Admin.Api",
            "ViajantesTurismo.Admin.Application",
            "ViajantesTurismo.Admin.Contracts",
            "ViajantesTurismo.Admin.Contracts.Application",
            "ViajantesTurismo.Admin.Contracts.Http",
            "ViajantesTurismo.Admin.Contracts.IntegrationEvents",
            "ViajantesTurismo.Admin.Domain",
            "ViajantesTurismo.Admin.Infrastructure"
        };
        var publicWebAssembly = Assembly.Load("ViajantesTurismo.Public.Web");

        // Act
        var referencedAssemblyNames = publicWebAssembly.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .ToHashSet(StringComparer.Ordinal);
        var unexpectedReferences = forbiddenReferences
            .Where(referencedAssemblyNames.Contains)
            .ToArray();

        // Assert
        unexpectedReferences.ShouldBeEmpty();
    }

    [Fact]
    public void Catalog_domain_should_not_depend_on_application_infrastructure_or_API()
    {
        var rule = Types().That().Are(CatalogDomainTypes)
            .Should().NotDependOnAny(CatalogApplicationTypes)
            .AndShould().NotDependOnAny(CatalogInfrastructureTypes)
            .AndShould().NotDependOnAny(CatalogApiTypes)
            .Because("the Catalog domain layer must stay persistence and transport agnostic");

        ArchRuleAssert.CheckRule(Architecture, rule);
    }

    [Fact]
    public void Catalog_application_should_not_depend_on_infrastructure_or_API()
    {
        var rule = Types().That().Are(CatalogApplicationTypes)
            .Should().NotDependOnAny(CatalogApiTypes)
            .AndShould().NotDependOnAny(CatalogInfrastructureTypes)
            .Because("Catalog application services should not reference adapters");

        ArchRuleAssert.CheckRule(Architecture, rule);
    }

    [Fact]
    public void Catalog_infrastructure_should_not_depend_on_API()
    {
        var rule = Types().That().Are(CatalogInfrastructureTypes)
            .Should().NotDependOnAny(CatalogApiTypes)
            .Because("Catalog infrastructure should remain independent of transport");

        ArchRuleAssert.CheckRule(Architecture, rule);
    }

    [Fact]
    public void Catalog_should_not_depend_on_admin_implementation_projects()
    {
        // Arrange
        var forbiddenReferences = new[]
        {
            "ViajantesTurismo.Admin.Api",
            "ViajantesTurismo.Admin.Application",
            "ViajantesTurismo.Admin.Domain",
            "ViajantesTurismo.Admin.Infrastructure"
        };
        var catalogAssemblies = ArchitectureProvider.Assemblies
            .Where(assembly => assembly.GetName().Name?.StartsWith("ViajantesTurismo.Catalog.", StringComparison.Ordinal) == true)
            .ToArray();

        // Act
        var unexpectedReferences = catalogAssemblies
            .SelectMany(assembly => assembly.GetReferencedAssemblies()
                .Select(reference => new { CatalogAssembly = assembly.GetName().Name, ReferencedAssembly = reference.Name }))
            .Where(reference => forbiddenReferences.Contains(reference.ReferencedAssembly, StringComparer.Ordinal))
            .Select(reference => $"{reference.CatalogAssembly} -> {reference.ReferencedAssembly}")
            .ToArray();

        // Assert
        unexpectedReferences.ShouldBeEmpty();
    }

    [Fact]
    public void Domain_application_and_contract_projects_should_not_reference_adapter_packages()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");

        // Act
        var unexpectedReferences = FindLayerAdapterPackageReferences(repositoryRoot);

        // Assert
        unexpectedReferences.ShouldBeEmpty();
    }

    [Fact]
    public void Project_references_should_follow_documented_layer_directions()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");

        // Act
        var unexpectedReferences = FindLayerProjectReferenceDirectionViolations(repositoryRoot);

        // Assert
        unexpectedReferences.ShouldBeEmpty();
    }

    [Fact]
    public void Domain_assemblies_should_not_reference_framework_adapters()
    {
        // Arrange
        Assembly[] domainAssemblies = [typeof(Tour).Assembly, CatalogDomainMarker.Assembly];

        // Act
        var unexpectedReferences = FindDomainFrameworkAssemblyReferences(domainAssemblies);

        // Assert
        unexpectedReferences.ShouldBeEmpty();
    }

    [Fact]
    public void Domain_analyzer_packages_should_be_referenced_by_exactly_the_domain_projects()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");

        // Act
        var violations = FindDomainAnalyzerActivationViolations(repositoryRoot);

        // Assert
        violations.ShouldBeEmpty();
    }

    [Fact]
    public void Domain_projects_should_not_reference_contract_projects()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");

        // Act
        var unexpectedReferences = FindDomainContractProjectReferences(repositoryRoot);

        // Assert
        unexpectedReferences.ShouldBeEmpty();
    }

    [Fact]
    public void Product_contract_projects_should_use_split_contract_suffixes()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");

        // Act
        var unexpectedProjects = FindUnsplitProductContractProjects(repositoryRoot);

        // Assert
        unexpectedProjects.ShouldBeEmpty();
    }

    [Fact]
    public void Abstraction_projects_should_not_reference_implementation_projects_or_adapter_packages()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");

        // Act
        var unexpectedReferences = FindAbstractionProjectImplementationReferences(repositoryRoot);

        // Assert
        unexpectedReferences.ShouldBeEmpty();
    }

    [Fact]
    public void Admin_infrastructure_uses_mediator_for_transaction_composition()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var infrastructure = Assembly.Load("ViajantesTurismo.Admin.Infrastructure");
        var flows = File.ReadAllText(Path.Combine(repositoryRoot, "docs", "architecture", "FLOWS.md"));
        var eventsAndMessaging = File.ReadAllText(
            Path.Combine(repositoryRoot, "docs", "domain", "EVENTS_AND_MESSAGING.md"));

        // Act
        var mediatorReferences = infrastructure.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => name?.StartsWith("SharedKernel.Mediator", StringComparison.Ordinal) == true)
            .Order(StringComparer.Ordinal)
            .ToArray();

        // Assert
        mediatorReferences.ShouldBe(["SharedKernel.Mediator", "SharedKernel.Mediator.Abstractions", "SharedKernel.Mediator.EntityFrameworkCore"]);
        flows.ShouldContain("SharedKernel.Mediator.EntityFrameworkCore", StringComparison.Ordinal);
        flows.ShouldNotContain("ServiceProviderIntegrationEventDispatcher", StringComparison.Ordinal);
        eventsAndMessaging.ShouldNotContain(
            "Event dispatch should extend `SharedKernel.Mediator`",
            StringComparison.Ordinal);
    }

    [Fact]
    public void Integration_event_contracts_and_catalog_application_should_not_reference_mediator_abstractions()
    {
        // Arrange
        var assemblies = new[]
        {
            Assembly.Load("SharedKernel.Messaging.IntegrationEvents"),
            Assembly.Load("ViajantesTurismo.Catalog.Application")
        };

        // Act
        var mediatorReferences = assemblies
            .SelectMany(assembly => assembly.GetReferencedAssemblies()
                .Where(reference => reference.Name?.StartsWith("SharedKernel.Mediator", StringComparison.Ordinal) == true)
                .Select(reference => $"{assembly.GetName().Name} -> {reference.Name}"))
            .ToArray();

        // Assert
        mediatorReferences.ShouldBeEmpty();
    }

    [Fact]
    public void Module_boundary_documentation_should_describe_enforced_rules()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");

        // Act
        var missingRules = FindModuleBoundaryDocumentationRuleGaps(repositoryRoot);

        // Assert
        missingRules.ShouldBeEmpty();
    }

}
