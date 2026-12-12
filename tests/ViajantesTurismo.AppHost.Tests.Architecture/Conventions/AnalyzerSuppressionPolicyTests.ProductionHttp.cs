using System.Xml.Linq;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

public sealed partial class AnalyzerSuppressionPolicyTests
{
    private static readonly HashSet<string> ApprovedProductionHttpPragmaSuppressions = [];

    [Fact]
    public void Production_HTTP_pragma_suppressions_should_require_one_allowlisted_statement_and_justification()
    {
        // Arrange
        const string broadSuppression = """
            public sealed class Registration
            {
                public void Configure()
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    RegisterFirst();
                    RegisterSecond();
            #pragma warning restore SKASPNET002
                }

                private void RegisterFirst() { }
                private void RegisterSecond() { }
            }
            """;
        const string missingJustificationSuppression = """
            public sealed class Registration
            {
                public void Configure()
                {
            #pragma warning disable SKASPNET002
                    Register();
            #pragma warning restore SKASPNET002
                }

                private void Register() { }
            }
            """;
        const string blockSuppression = """
            public sealed class Registration
            {
                public void Configure()
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    {
                        RegisterFirst();
                        RegisterSecond();
                    }
            #pragma warning restore SKASPNET002
                }

                private void RegisterFirst() { }
                private void RegisterSecond() { }
            }
            """;
        const string controlFlowSuppression = """
            public sealed class Registration
            {
                public void Configure(bool enabled)
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    if (enabled)
                    {
                        Register();
                    }
            #pragma warning restore SKASPNET002
                }

                private void Register() { }
            }
            """;
        const string nestedBlockSuppression = """
            public sealed class Registration
            {
                public void Configure()
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    Run(() =>
                    {
                        RegisterFirst();
                        RegisterSecond();
                    });
            #pragma warning restore SKASPNET002
                }

                private void Run(System.Action action) { }
                private void RegisterFirst() { }
                private void RegisterSecond() { }
            }
            """;
        const string multipleInvocationSuppression = """
            public sealed class Registration
            {
                public void Configure(ServiceCollection services)
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    _ = (services.AddHttpClient("catalog-api"), services.AddHttpClient("branding-api"));
            #pragma warning restore SKASPNET002
                }
            }
            """;
        const string conditionalExpressionSuppression = """
            public sealed class Registration
            {
                public void Configure(ServiceCollection services, bool useCatalog)
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    _ = useCatalog ? services.AddHttpClient("catalog-api") : services.AddHttpClient("branding-api");
            #pragma warning restore SKASPNET002
                }
            }
            """;
        const string nestedDestinationAssignmentSuppression = """
            public sealed class Registration
            {
                public void Configure(ServiceCollection services)
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    services.AddHttpClient(ResourceNames.CatalogApi, client => client.BaseAddress = new Uri($"https+http://{ResourceNames.Api}"));
            #pragma warning restore SKASPNET002
                }
            }
            """;
        const string objectCreationAssignmentSuppression = """
            public sealed class Registration
            {
                public void Configure(HttpClient client, HttpRequestMessage request, Uri brandingUri, Uri catalogUri)
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    var pair = new Pair(client.BaseAddress = brandingUri, request.RequestUri = catalogUri);
            #pragma warning restore SKASPNET002
                }
            }
            """;
        const string exactAssignmentSuppression = """
            public sealed class Registration
            {
                public void Configure(HttpClient client)
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    client.BaseAddress = new Uri("https+http://branding-api");
            #pragma warning restore SKASPNET002
                }
            }
            """;
        const string exactAliasAssignmentSuppression = """
            public sealed class Registration
            {
                public void Configure(HttpClient client, Uri brandingUri)
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    client.BaseAddress = brandingUri;
            #pragma warning restore SKASPNET002
                }
            }
            """;
        const string typedNamedClientSuppression = """
            public sealed class Registration
            {
                public void Configure(ServiceCollection services)
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    services.AddHttpClient<IBrandingApiClient, BrandingApiClient>(ResourceNames.CatalogApi);
            #pragma warning restore SKASPNET002
                }
            }
            """;
        const string multipleTypedClientSuppression = """
            public sealed class Registration
            {
                public void Configure(ServiceCollection services)
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    services.AddHttpClient<ICatalogClient, BrandingAdapter>();
            #pragma warning restore SKASPNET002
                }
            }
            """;
        const string exactExpressionSuppression = """
            public sealed class Registration
            {
                public void Configure()
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    Register();
            #pragma warning restore SKASPNET002
                }

                private void Register() { }
            }
            """;
        const string exactLocalSuppression = """
            public sealed class Registration
            {
                public void Configure()
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    var registration = Register();
            #pragma warning restore SKASPNET002
                }

                private object Register() => new();
            }
            """;
        const string exactReturnSuppression = """
            public sealed class Registration
            {
                public object Configure()
                {
            #pragma warning disable SKASPNET002 // Justification: approved synchronous exception reviewed by architecture owners.
                    return Register();
            #pragma warning restore SKASPNET002
                }

                private object Register() => new();
            }
            """;

        // Act
        var broadPragmaViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(broadSuppression, "BroadSuppression.cs");
        var missingJustificationViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(missingJustificationSuppression, "MissingJustification.cs");
        var blockPragmaViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(blockSuppression, "BlockSuppression.cs");
        var controlFlowViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(controlFlowSuppression, "ControlFlowSuppression.cs");
        var nestedBlockViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(nestedBlockSuppression, "NestedBlockSuppression.cs");
        var multipleInvocationViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(multipleInvocationSuppression, "MultipleInvocationSuppression.cs");
        var conditionalExpressionViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(conditionalExpressionSuppression, "ConditionalExpressionSuppression.cs");
        var nestedDestinationAssignmentViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(nestedDestinationAssignmentSuppression, "NestedDestinationAssignmentSuppression.cs");
        var objectCreationAssignmentViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(objectCreationAssignmentSuppression, "ObjectCreationAssignmentSuppression.cs");
        var exactAssignmentViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(exactAssignmentSuppression, "ExactAssignmentSuppression.cs");
        var exactAliasAssignmentViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(exactAliasAssignmentSuppression, "ExactAliasAssignmentSuppression.cs");
        var typedNamedClientViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(typedNamedClientSuppression, "TypedNamedClientSuppression.cs");
        var multipleTypedClientViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(multipleTypedClientSuppression, "MultipleTypedClientSuppression.cs");
        var exactExpressionViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(exactExpressionSuppression, "ExactExpressionSuppression.cs");
        var exactLocalViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(exactLocalSuppression, "ExactLocalSuppression.cs");
        var exactReturnViolations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(exactReturnSuppression, "ExactReturnSuppression.cs");

        // Assert
        broadPragmaViolations.ShouldNotBeEmpty();
        missingJustificationViolations.ShouldContain(static violation => violation.Contains("missing '// Justification: ...'", StringComparison.Ordinal));
        blockPragmaViolations.ShouldNotBeEmpty();
        controlFlowViolations.ShouldNotBeEmpty();
        nestedBlockViolations.ShouldNotBeEmpty();
        multipleInvocationViolations.ShouldNotBeEmpty();
        conditionalExpressionViolations.ShouldNotBeEmpty();
        nestedDestinationAssignmentViolations.ShouldNotBeEmpty();
        objectCreationAssignmentViolations.ShouldNotBeEmpty();
        exactExpressionViolations.ShouldBeEmpty();
        exactLocalViolations.ShouldBeEmpty();
        exactReturnViolations.ShouldBeEmpty();
        exactAssignmentViolations.ShouldBeEmpty();
        exactAliasAssignmentViolations.ShouldBeEmpty();
        typedNamedClientViolations.ShouldNotBeEmpty();
        multipleTypedClientViolations.ShouldNotBeEmpty();
    }

    [Fact]
    public void Active_conditional_pragma_suppressions_should_be_inspected()
    {
        // Arrange
        const string source = """
            #if NET10_0
            #pragma warning disable SKASPNET002
            services.AddHttpClient(ResourceNames.CatalogApi);
            #pragma warning restore SKASPNET002
            #endif
            """;

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(
            source,
            "ConditionalRegistration.cs");

        // Assert
        violations.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("NET10_0_OR_GREATER")]
    [InlineData("NETSTANDARD2_0")]
    public void Every_conditional_pragma_branch_should_be_inspected(string symbol)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        var source = $$"""
            #if {{symbol}}
            #pragma warning disable SKASPNET002
            services.AddHttpClient(ResourceNames.CatalogApi);
            #pragma warning restore SKASPNET002
            #endif
            """;

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindUnapprovedPragmaWarningSuppressionsInSource(
            source,
            "ConditionalRegistration.cs");

        // Assert
        violations.ShouldNotBeEmpty();
    }

    [Fact]
    public void Production_HTTP_source_suppressions_should_be_exact_site_and_allowlisted()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var sourceFiles = AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.cs")
            .Where(path => !AnalyzerSuppressionPolicyTestsHelpers.IsIgnoredPath(path))
            .Where(path => !AnalyzerSuppressionPolicyTestsHelpers.IsGeneratedSource(repositoryRoot, path))
            .ToArray();

        // Act
        var actualSuppressions = sourceFiles
            .SelectMany(path => AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpPragmaSuppressions(repositoryRoot, path))
            .ToHashSet(StringComparer.Ordinal);
        var attributeSuppressions = sourceFiles
            .SelectMany(path => AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressions(repositoryRoot, path))
            .ToArray();
        var matchesAllowlist = actualSuppressions.SetEquals(ApprovedProductionHttpPragmaSuppressions);

        // Assert
        matchesAllowlist.ShouldBeTrue(
            $"Expected SKASPNET002 pragma suppressions to match the code-owner-reviewed exact-site allowlist, but found:{Environment.NewLine}{string.Join(Environment.NewLine, actualSuppressions)}");
        attributeSuppressions.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("[System.Diagnostics.CodeAnalysis.SuppressMessage(\"Architecture\", \"SKASPNET002: Production HTTP\")] public sealed class Suppressed { }")]
    [InlineData("[System.Diagnostics.CodeAnalysis.SuppressMessage(\"Architecture\", \"SK\" + \"ASPNET002\")] public sealed class Suppressed { }")]
    [InlineData("[System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(\"Architecture\", \"SKASPNET002\")] public sealed class Suppressed { }")]
    [InlineData("[System.Diagnostics.CodeAnalysis.SuppressMessage(category: \"Architecture\", \"SKASPNET002\")] public sealed class Suppressed { }")]
    [InlineData("[System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(category: \"Architecture\", \"SKASPNET002\")] public sealed class Suppressed { }")]
    [InlineData("using Suppress = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute; [Suppress(\"Architecture\", \"SKASPNET002\")] public sealed class Suppressed { }")]
    public void Production_HTTP_suppress_message_attributes_should_be_rejected(string source)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(source);

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(source, "Suppression.cs");

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("SuppressMessageAttribute")]
    [InlineData("UnconditionalSuppressMessageAttribute")]
    public void Global_suppression_aliases_should_be_rejected_across_source_files(string attributeType)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(attributeType);
        var aliasSource = $"global using Ignore = System.Diagnostics.CodeAnalysis.{attributeType};";
        const string consumerSource = "[assembly: Ignore(\"Architecture\", \"SKASPNET002\")]";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(aliasSource, "GlobalAliases.cs")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(consumerSource, "GlobalSuppressions.cs"))
            .ToArray();

        // Assert
        violations.ShouldNotBeEmpty();
    }

    [Fact]
    public void Global_suppression_namespace_imports_should_not_hide_unqualified_attributes()
    {
        // Arrange
        const string globalUsingSource = "global using System.Diagnostics.CodeAnalysis;";
        const string consumerSource = "[assembly: UnconditionalSuppressMessage(\"Architecture\", \"SKASPNET002\")]";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
                globalUsingSource,
                "GlobalUsings.cs")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
                consumerSource,
                "GlobalSuppressions.cs"))
            .ToArray();

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Fact]
    public void Global_suppression_namespace_aliases_should_not_hide_qualified_attributes()
    {
        // Arrange
        const string globalUsingSource = "global using CA = System.Diagnostics.CodeAnalysis;";
        const string consumerSource = "[assembly: CA::SuppressMessage(\"Architecture\", \"SKASPNET002\")]";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
                globalUsingSource,
                "GlobalUsings.cs")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
                consumerSource,
                "GlobalSuppressions.cs"))
            .ToArray();

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Fact]
    public void Conditional_global_suppression_namespace_aliases_should_be_rejected()
    {
        // Arrange
        const string globalUsingSource = """
            #if NETSTANDARD2_0
            global using CA = System.Diagnostics.CodeAnalysis;
            #endif
            """;
        const string consumerSource = "[assembly: CA::SuppressMessage(\"Architecture\", \"SKASPNET002\")]";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
                globalUsingSource,
                "ConditionalGlobalUsings.cs")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
                consumerSource,
                "GlobalSuppressions.cs"))
            .ToArray();

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("SuppressMessageAttribute")]
    [InlineData("UnconditionalSuppressMessageAttribute")]
    public void Conditional_global_suppression_aliases_should_be_rejected_across_source_files(string attributeType)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(attributeType);
        var aliasSource = $$"""
            #if NET10_0
            global using Ignore = System.Diagnostics
                /* split to exercise disabled trivia */
                .CodeAnalysis.{{attributeType}};
            #endif
            """;
        const string consumerSource = "[assembly: Ignore(\"Architecture\", \"SKASPNET002\")]";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(aliasSource, "ConditionalGlobalAliases.cs")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(consumerSource, "GlobalSuppressions.cs"))
            .ToArray();

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Fact]
    public void Conditional_unrelated_global_aliases_should_not_be_rejected()
    {
        // Arrange
        const string aliasSource = """
            #if NET10_0
            global using Ignore = Contoso.SuppressMessageAttribute;
            #endif
            """;
        const string consumerSource = "[assembly: Ignore(\"Architecture\", \"SKASPNET002\")]";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(aliasSource, "ConditionalGlobalAliases.cs")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(consumerSource, "GlobalSuppressions.cs"))
            .ToArray();

        // Assert
        violations.ShouldBeEmpty();
    }

    [Fact]
    public void Active_conditional_suppress_message_attributes_should_be_rejected()
    {
        // Arrange
        const string suppressionAttributeName = "SuppressMessage";
        var source = $$"""
            #if NET10_0
            [assembly: System.Diagnostics.CodeAnalysis.{{suppressionAttributeName}}("Architecture", "SKASPNET002")]
            #endif
            """;

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
            source,
            "ConditionalSuppressions.cs");

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("NET10_0_OR_GREATER")]
    [InlineData("NETSTANDARD2_0")]
    public void Every_conditional_suppress_message_branch_should_be_inspected(string symbol)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        const string suppressionAttributeName = "SuppressMessage";
        var source = $$"""
            #if {{symbol}}
            [assembly: System.Diagnostics.CodeAnalysis.{{suppressionAttributeName}}("Architecture", "SKASPNET002")]
            #endif
            """;

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
            source,
            "ConditionalSuppressions.cs");

        // Assert
        violations.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage(\"Style\", \"CA1822\")]")]
    [InlineData("using Ignore = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;")]
    public void Unrelated_conditional_suppression_content_should_remain_allowed(string conditionalContent)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(conditionalContent);
        var source = $$"""
            #if NETSTANDARD2_0
            {{conditionalContent}}
            #endif
            """;

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
            source,
            "ConditionalSuppressions.cs");

        // Assert
        violations.ShouldBeEmpty();
    }

    [Fact]
    public void Custom_same_name_suppress_message_attributes_should_not_be_rejected()
    {
        // Arrange
        const string source = """
            [assembly: Contoso.SuppressMessage("Architecture", "SKASPNET002")]

            namespace Contoso
            {
                public sealed class SuppressMessageAttribute : System.Attribute
                {
                    public SuppressMessageAttribute(string category, string checkId)
                    {
                    }
                }
            }
            """;

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
            source,
            "CustomSuppressions.cs");

        // Assert
        violations.ShouldBeEmpty();
    }

    [Fact]
    public void Cross_file_custom_same_name_suppress_message_attributes_should_not_be_rejected()
    {
        // Arrange
        const string attributeSource = """
            namespace Contoso;

            public sealed class SuppressMessageAttribute : System.Attribute
            {
                public SuppressMessageAttribute(string category, string checkId)
                {
                }
            }
            """;
        const string consumerSource = "using Contoso; [assembly: SuppressMessage(\"Architecture\", \"SKASPNET002\")]";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
                attributeSource,
                "CustomAttribute.cs")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(
                consumerSource,
                "CustomSuppressions.cs"))
            .ToArray();
        var repositoryPolicyMatch = AnalyzerSuppressionPolicyTestsHelpers.ContainsFrameworkSuppressMessageAttribute(
            consumerSource);

        // Assert
        violations.ShouldBeEmpty();
        repositoryPolicyMatch.ShouldBeFalse();
    }

    [Theory]
    [InlineData("src/ViajantesTurismo.Admin.Api/GeneratedClient.g.cs", "namespace Demo;")]
    [InlineData("src/ViajantesTurismo.Admin.Api/GeneratedClient.g.i.cs", "namespace Demo;")]
    [InlineData("src/ViajantesTurismo.Admin.Api/TemporaryGeneratedFile_Client.cs", "namespace Demo;")]
    [InlineData("src/ViajantesTurismo.Catalog.Api/HiddenClient.cs", "// <auto-generated />\nnamespace Demo;")]
    [InlineData("src/ViajantesTurismo.Catalog.Api/HiddenClient.cs", "// <autogenerated />\nnamespace Demo;")]
    [InlineData("src/ViajantesTurismo.Catalog.Api/HiddenClient.cs", "[System.CodeDom.Compiler.GeneratedCode(\"tool\", \"1\")] internal sealed class HiddenClient;")]
    [InlineData("src/ViajantesTurismo.Catalog.Api/HiddenClient.cs", "using Generated = System.CodeDom.Compiler.GeneratedCodeAttribute; [Generated(\"tool\", \"1\")] internal sealed class HiddenClient;")]
    public void Production_API_generated_sources_should_be_rejected(string relativePath, string source)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        // Act
        var isBypass = AnalyzerSuppressionPolicyTestsHelpers.IsUnapprovedProductionApiGeneratedSource(
            relativePath,
            source);

        // Assert
        isBypass.ShouldBeTrue();
    }

    [Fact]
    public void Committed_production_API_sources_should_not_bypass_the_analyzer_as_generated()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var sourceFiles = AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.cs")
            .Where(path => !AnalyzerSuppressionPolicyTestsHelpers.IsIgnoredPath(path))
            .ToArray();

        // Act
        var violations = sourceFiles
            .Select(path => (
                RelativePath: Path.GetRelativePath(repositoryRoot, path).Replace('\\', '/'),
                Source: File.ReadAllText(path)))
            .Where(candidate => AnalyzerSuppressionPolicyTestsHelpers.IsUnapprovedProductionApiGeneratedSource(
                candidate.RelativePath,
                candidate.Source))
            .Select(static candidate => candidate.RelativePath)
            .ToArray();

        // Assert
        violations.ShouldBeEmpty();
    }

    [Fact]
    public void General_suppression_policy_should_inspect_inactive_namespace_aliases()
    {
        // Arrange
        const string source = """
            #if NETSTANDARD2_0
            using CA = System.Diagnostics.CodeAnalysis;
            [assembly: CA::SuppressMessage("Style", "CA1822")]
            #endif
            """;

        // Act
        var containsSuppression = AnalyzerSuppressionPolicyTestsHelpers.ContainsFrameworkSuppressMessageAttribute(source);

        // Assert
        containsSuppression.ShouldBeTrue();
    }

    [Fact]
    public void Multiline_global_suppression_aliases_should_be_rejected()
    {
        // Arrange
        const string aliasSource = """
            global using Ignore = System.Diagnostics
                /* split active syntax */
                .CodeAnalysis.SuppressMessageAttribute;
            """;
        const string consumerSource = "[assembly: Ignore(\"Architecture\", \"SKASPNET002\")]";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(aliasSource, "GlobalAliases.cs")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(consumerSource, "GlobalSuppressions.cs"))
            .ToArray();

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Fact]
    public void Alias_like_text_inside_disabled_block_comments_should_not_be_rejected()
    {
        // Arrange
        const string source = """
            #if NET10_0
            /*
            global using Ignore = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;
            */
            #endif
            """;

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(source, "CommentedAliases.cs");

        // Assert
        violations.ShouldBeEmpty();
    }

    [Fact]
    public void Unresolved_cross_file_suppress_message_check_IDs_should_be_rejected()
    {
        // Arrange
        const string idsSource = "public static class RuleIds { public const string HttpBoundary = \"SKASPNET002\"; }";
        const string suppressionSource = """
            using Ignore = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;
            [assembly: Ignore("Architecture", RuleIds.HttpBoundary)]
            """;

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(idsSource, "RuleIds.cs")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(suppressionSource, "Suppressions.cs"))
            .ToArray();

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Fact]
    public void Resolved_non_target_suppress_message_check_IDs_should_remain_allowed()
    {
        // Arrange
        const string source = """
            using Ignore = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;
            [assembly: Ignore("Architecture", RuleIds.OtherBoundary)]

            public static class RuleIds
            {
                public const string OtherBoundary = "OTHER001";
            }
            """;

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindProductionHttpSuppressMessageSuppressionsInSource(source, "Suppressions.cs");

        // Assert
        violations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("dotnet_diagnostic.SKASPNET002.severity = none")]
    [InlineData("dotnet_diagnostic.SKASPNET002.severity = silent")]
    [InlineData("dotnet_diagnostic.SKASPNET002.severity = suggestion")]
    [InlineData("dotnet_diagnostic.SKASPNET003.severity = none")]
    [InlineData("dotnet_diagnostic.SKASPNET003.severity = suggestion")]
    [InlineData("dotnet_analyzer_diagnostic.category-Architecture.severity = none")]
    [InlineData("dotnet_analyzer_diagnostic.category-Architecture.severity = silent")]
    [InlineData("dotnet_analyzer_diagnostic.category-Architecture.severity = suggestion")]
    [InlineData("dotnet_analyzer_diagnostic.severity = none")]
    [InlineData("dotnet_analyzer_diagnostic.severity = silent")]
    [InlineData("dotnet_analyzer_diagnostic.severity = suggestion")]
    public void Production_HTTP_severity_suppressions_should_be_rejected(string setting)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(setting);

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindBroadProductionHttpSuppressionsInSource(setting, ".editorconfig");

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Fact]
    public void Production_API_generated_code_sections_should_be_rejected()
    {
        // Arrange
        const string editorConfig = """
            [src/ViajantesTurismo.Admin.Api/**.cs]
            generated_code = true
            """;

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindBroadProductionHttpSuppressionsInSource(
            editorConfig,
            ".editorconfig");

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("<NoWarn>skaspnet002</NoWarn>")]
    [InlineData("<NoWarn>&#x53;KASPNET002</NoWarn>")]
    [InlineData("<NoWarn><![CDATA[SKASPNET002]]></NoWarn>")]
    [InlineData("<NoWarn>$(NoWarn);SKASPNET003</NoWarn>")]
    [InlineData("<WarningsNotAsErrors>CS0001,SKASPNET002</WarningsNotAsErrors>")]
    [InlineData("<warningsnotaserrors>$(WarningsNotAsErrors);skaspnet002</warningsnotaserrors>")]
    [InlineData("<WarningsNotAsErrors>CS0618</WarningsNotAsErrors>")]
    [InlineData("<Project><PropertyGroup><TreatWarningsAsErrors>false</TreatWarningsAsErrors></PropertyGroup></Project>")]
    [InlineData("<Project><ItemGroup><GlobalAnalyzerConfigFiles Include=\"policy.txt\" /></ItemGroup></Project>")]
    [InlineData("<Project><PropertyGroup><CodeAnalysisRuleSet>disable-skaspnet002.ruleset</CodeAnalysisRuleSet></PropertyGroup></Project>")]
    public void Production_HTTP_msbuild_suppressions_should_be_rejected(string setting)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(setting);

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindBroadProductionHttpSuppressionsInSource(setting, "Project.csproj");

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("RunAnalyzers", "false")]
    [InlineData("RunAnalyzers", "0")]
    [InlineData("RunAnalyzers", "off")]
    [InlineData("RunAnalyzersDuringBuild", "false")]
    [InlineData("RunAnalyzersDuringBuild", "no")]
    public void Analyzer_execution_disabling_values_should_be_rejected(string propertyName, string value)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var project = $"<Project><PropertyGroup><{propertyName}>{value}</{propertyName}></PropertyGroup></Project>";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindBroadProductionHttpSuppressionsInSource(project, "Project.csproj");

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("RunAnalyzers")]
    [InlineData("RunAnalyzersDuringBuild")]
    public void Explicitly_enabled_analyzer_execution_should_remain_allowed(string propertyName)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        var project = $"<Project><PropertyGroup><{propertyName}>true</{propertyName}></PropertyGroup></Project>";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindBroadProductionHttpSuppressionsInSource(project, "Project.csproj");

        // Assert
        violations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("EditorConfigFiles", "Include", "policy.txt")]
    [InlineData("EditorConfigFiles", "Update", "policy.rules")]
    [InlineData("GlobalAnalyzerConfigFiles", "Include", "policy.custom")]
    [InlineData("GlobalAnalyzerConfigFiles", "Update", "policy.settings")]
    public void Repository_declared_analyzer_config_inputs_should_be_rejected_before_they_can_suppress_the_rule(
        string itemName,
        string operation,
        string path)
    {
        // Arrange
        ArgumentException.ThrowIfNullOrWhiteSpace(itemName);
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var project = $"<Project><ItemGroup><{itemName} {operation}=\"{path}\" /></ItemGroup></Project>";
        const string policy = "dotnet_diagnostic.SKASPNET002.severity = none";

        // Act
        var inputViolations = AnalyzerSuppressionPolicyTestsHelpers.FindBroadProductionHttpSuppressionsInSource(project, "Project.csproj");
        var policyViolations = AnalyzerSuppressionPolicyTestsHelpers.FindBroadProductionHttpSuppressionsInSource(policy, "policy.txt");

        // Assert
        inputViolations.ShouldHaveSingleItem();
        policyViolations.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("""<Project><ItemGroup><PackageReference Include="PandaBear.SharedKernel.AspNetCore.Analyzers" PrivateAssets="all" /></ItemGroup></Project>""")]
    [InlineData("""<Project><ItemGroup><PackageReference Include="pandabear.sharedkernel.aspnetcore.analyzers"><PrivateAssets>all</PrivateAssets></PackageReference></ItemGroup></Project>""")]
    [InlineData("""<Project><ItemGroup><PackageReference Update="PandaBear.SharedKernel.AspNetCore.Analyzers" PrivateAssets="all" /></ItemGroup></Project>""")]
    [InlineData("""<Project><ItemGroup><GlobalPackageReference Include="PandaBear.SharedKernel.AspNetCore.Analyzers" /></ItemGroup></Project>""")]
    [InlineData("""<Project><ItemGroup><Analyzer Include="../SharedKernel.AspNetCore.Analyzers.dll" /></ItemGroup></Project>""")]
    public void Production_HTTP_analyzer_opt_in_shapes_should_be_detected(string projectXml)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(projectXml);

        // Act
        var enablesAnalyzer = AnalyzerSuppressionPolicyTestsHelpers.EnablesProductionHttpAnalyzerInProject(projectXml);

        // Assert
        enablesAnalyzer.ShouldBeTrue();
    }

    [Fact]
    public void Other_package_references_should_not_enable_the_production_HTTP_analyzer()
    {
        // Arrange
        const string projectXml = """
            <Project><ItemGroup>
                <PackageReference Include="PandaBear.SharedKernel.AspNetCore" />
                <PackageReference Include="PandaBear.SharedKernel.AspNetCore.CodeFixes" PrivateAssets="all" />
            </ItemGroup></Project>
            """;

        // Act
        var enablesAnalyzer = AnalyzerSuppressionPolicyTestsHelpers.EnablesProductionHttpAnalyzerInProject(projectXml);

        // Assert
        enablesAnalyzer.ShouldBeFalse();
    }

    [Theory]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.AspNetCore.Analyzers" PrivateAssets="all" ExcludeAssets="analyzers" />""")]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.AspNetCore.Analyzers" PrivateAssets="all" ExcludeAssets="all" />""")]
    [InlineData("""<PackageReference Include="PandaBear.SharedKernel.AspNetCore.Analyzers" PrivateAssets="all"><IncludeAssets>compile</IncludeAssets></PackageReference>""")]
    [InlineData("""<PackageReference Update="PandaBear.SharedKernel.AspNetCore.Analyzers" ExcludeAssets="runtime;analyzers" />""")]
    [InlineData("""<PackageReference Remove="PandaBear.SharedKernel.AspNetCore.Analyzers" />""")]
    public void Production_HTTP_analyzer_references_that_drop_the_analyzer_should_be_rejected(string item)
    {
        // Arrange
        var projectXml = $"<Project><ItemGroup>{item}</ItemGroup></Project>";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindWeakenedProductionHttpAnalyzerReferencesInProject(projectXml, "Project.csproj");

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("""<AdditionalFiles Remove="$(MSBuildThisFileDirectory).config/ServiceBoundaries.txt" />""")]
    [InlineData("""<AdditionalFiles Remove="**/servicEboundaries.txt" />""")]
    [InlineData("""<AdditionalFiles Remove="@(AdditionalFiles)" />""")]
    [InlineData("""<AdditionalFiles Remove="**/*.txt" />""")]
    public void Removing_the_service_boundary_catalog_from_the_compiler_should_be_rejected(string item)
    {
        // Arrange
        var projectXml = $"<Project><ItemGroup>{item}</ItemGroup></Project>";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindServiceBoundaryCatalogRemovalsInProject(projectXml, "Project.csproj");

        // Assert
        violations.ShouldHaveSingleItem();
    }

    [Fact]
    public void Removing_another_additional_file_should_remain_allowed()
    {
        // Arrange
        const string projectXml = """<Project><ItemGroup><AdditionalFiles Remove="CodeMetricsConfig.txt" /></ItemGroup></Project>""";

        // Act
        var violations = AnalyzerSuppressionPolicyTestsHelpers.FindServiceBoundaryCatalogRemovalsInProject(projectXml, "Project.csproj");

        // Assert
        violations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""<ItemGroup><AdditionalFiles Include="$(MSBuildThisFileDirectory).config/ServiceBoundaries.txt" /></ItemGroup>""")]
    [InlineData("""<ItemGroup Condition="'$(MSBuildProjectName)' == 'ViajantesTurismo.Admin.Api'"><AdditionalFiles Include="$(MSBuildThisFileDirectory).config/ServiceBoundaries.txt" /></ItemGroup>""")]
    [InlineData("""<ItemGroup Condition="'$(MSBuildProjectExtension)' == '.csproj' and $([System.String]::Copy('$(MSBuildProjectDirectory)').StartsWith('$(MSBuildThisFileDirectory)src'))"><AdditionalFiles Include="$(MSBuildThisFileDirectory).config/ServiceBoundaries.txt" Condition="'$(Configuration)' == 'Release'" /></ItemGroup>""")]
    [InlineData("""<ItemGroup Condition="'$(MSBuildProjectExtension)' == '.csproj' and $([System.String]::Copy('$(MSBuildProjectDirectory)').StartsWith('$(MSBuildThisFileDirectory)src'))"><AdditionalFiles Include="$(MSBuildThisFileDirectory).config/GovernedLiterals.txt" /></ItemGroup>""")]
    public void A_catalog_that_is_not_passed_to_every_source_project_should_be_rejected(string itemGroup)
    {
        // Arrange
        var buildFileXml = $"<Project>{itemGroup}</Project>";

        // Act
        var passesCatalog = AnalyzerSuppressionPolicyTestsHelpers.PassesServiceBoundaryCatalogToSourceProjects(buildFileXml);

        // Assert
        passesCatalog.ShouldBeFalse();
    }

    [Fact]
    public void Repository_policy_files_should_not_suppress_production_HTTP_enforcement()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var policyFiles = AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.csproj")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.props"))
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.targets"))
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, ".editorconfig"))
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.globalconfig"))
            .Where(path => !AnalyzerSuppressionPolicyTestsHelpers.IsIgnoredPath(path))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        // Act
        var broadSettings = policyFiles
            .SelectMany(path => AnalyzerSuppressionPolicyTestsHelpers.FindBroadProductionHttpSuppressions(repositoryRoot, path))
            .ToArray();

        // Assert
        broadSettings.ShouldBeEmpty();
    }

    [Fact]
    public void Production_HTTP_analyzer_should_be_the_shared_kernel_package_enabled_in_every_production_API()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var allProjectFiles = AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.csproj")
            .Where(path => !AnalyzerSuppressionPolicyTestsHelpers.IsIgnoredPath(path))
            .ToArray();
        var productionApiProjects = Directory.GetFiles(
            Path.Combine(repositoryRoot, "src"),
            "ViajantesTurismo.*.Api.csproj",
            SearchOption.AllDirectories)
            .Where(path => !AnalyzerSuppressionPolicyTestsHelpers.IsIgnoredPath(path))
            .ToArray();
        var centralBuildFiles = AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.props")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.targets"))
            .Where(path => !AnalyzerSuppressionPolicyTestsHelpers.IsIgnoredPath(path))
            .ToArray();

        // Act
        var productionApiProjectSet = productionApiProjects.ToHashSet(StringComparer.Ordinal);
        var enabledProductionProjects = productionApiProjects
            .Where(AnalyzerSuppressionPolicyTestsHelpers.EnablesProductionHttpAnalyzer)
            .ToArray();
        var enabledNonProductionProjects = allProjectFiles
            .Where(path => !productionApiProjectSet.Contains(path))
            .Where(AnalyzerSuppressionPolicyTestsHelpers.EnablesProductionHttpAnalyzer)
            .Select(path => Path.GetRelativePath(repositoryRoot, path).Replace('\\', '/'))
            .ToArray();
        var centralAnalyzerEnablement = centralBuildFiles
            .Where(path => !string.Equals(Path.GetFileName(path), "Directory.Packages.props", StringComparison.Ordinal))
            .Where(AnalyzerSuppressionPolicyTestsHelpers.EnablesProductionHttpAnalyzer)
            .Select(path => Path.GetRelativePath(repositoryRoot, path).Replace('\\', '/'))
            .ToArray();
        var weakenedAnalyzerReferences = allProjectFiles.Concat(centralBuildFiles)
            .SelectMany(path => AnalyzerSuppressionPolicyTestsHelpers.FindWeakenedProductionHttpAnalyzerReferences(repositoryRoot, path))
            .ToArray();

        // Assert
        productionApiProjects.Length.ShouldBe(2);
        enabledProductionProjects.ShouldBe(productionApiProjects);
        enabledNonProductionProjects.ShouldBeEmpty();
        centralAnalyzerEnablement.ShouldBeEmpty();
        weakenedAnalyzerReferences.ShouldBeEmpty();
    }

    [Fact]
    public void Service_boundary_catalog_should_reach_every_production_API()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var catalogPath = Path.Combine(repositoryRoot, ".config", "ServiceBoundaries.txt");
        var productionApiAssemblies = Directory.GetFiles(
            Path.Combine(repositoryRoot, "src"),
            "ViajantesTurismo.*.Api.csproj",
            SearchOption.AllDirectories)
            .Where(path => !AnalyzerSuppressionPolicyTestsHelpers.IsIgnoredPath(path))
            .Select(static path => Path.GetFileNameWithoutExtension(path))
            .Order(StringComparer.Ordinal)
            .ToArray();
        var buildFiles = AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.csproj")
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.props"))
            .Concat(AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.targets"))
            .Where(path => !AnalyzerSuppressionPolicyTestsHelpers.IsIgnoredPath(path))
            .ToArray();

        // Act
        var catalogAssemblies = AnalyzerSuppressionPolicyTestsHelpers.ReadServiceBoundaryCatalogAssemblies(File.ReadAllText(catalogPath))
            .Order(StringComparer.Ordinal)
            .ToArray();
        var passesCatalog = AnalyzerSuppressionPolicyTestsHelpers.PassesServiceBoundaryCatalogToSourceProjects(
            File.ReadAllText(Path.Combine(repositoryRoot, "Directory.Build.props")));
        var catalogRemovals = buildFiles
            .SelectMany(path => AnalyzerSuppressionPolicyTestsHelpers.FindServiceBoundaryCatalogRemovals(repositoryRoot, path))
            .ToArray();

        // Assert
        productionApiAssemblies.Length.ShouldBe(2);
        catalogAssemblies.ShouldBe(productionApiAssemblies);
        passesCatalog.ShouldBeTrue();
        catalogRemovals.ShouldBeEmpty();
    }

    [Fact]
    public void Repository_should_own_no_analyzer_and_take_naming_rules_from_the_shared_kernel()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var sourceRoot = Path.Combine(repositoryRoot, "src") + Path.DirectorySeparatorChar;
        var allProjectFiles = AnalyzerSuppressionPolicyTestsHelpers.EnumerateRepositoryFiles(repositoryRoot, "*.csproj")
            .Where(path => !AnalyzerSuppressionPolicyTestsHelpers.IsIgnoredPath(path))
            .ToArray();
        var domainProjects = allProjectFiles
            .Where(path => path.StartsWith(sourceRoot, StringComparison.Ordinal) && path.EndsWith(".Domain.csproj", StringComparison.Ordinal))
            .ToArray();

        // Act
        var roslynComponentProjects = allProjectFiles
            .Where(static path => XDocument.Load(path).Descendants("IsRoslynComponent")
                .Any(static element => string.Equals(element.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase)))
            .Select(path => Path.GetRelativePath(repositoryRoot, path).Replace('\\', '/'))
            .ToArray();
        var domainProjectsWithErrorClassRule = domainProjects
            .Where(static path => XDocument.Load(path).Descendants("PackageReference")
                .Any(static reference => string.Equals(
                    reference.Attribute("Include")?.Value,
                    "PandaBear.SharedKernel.Domain.Analyzers",
                    StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        var rootBuildProperties = File.ReadAllText(Path.Combine(repositoryRoot, "Directory.Build.props"));
        var editorConfig = File.ReadAllLines(Path.Combine(repositoryRoot, ".editorconfig"));
        var integrationEventSuffixSettings = editorConfig
            .Select(static line => string.Concat(line.Where(static character => !char.IsWhiteSpace(character))))
            .Where(static line => line.StartsWith("dotnet_diagnostic.SKSTYLE022.severity=", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var errorClassSuffixSettings = editorConfig
            .Select(static line => string.Concat(line.Where(static character => !char.IsWhiteSpace(character))))
            .Where(static line => line.StartsWith("dotnet_diagnostic.SKDOM004.severity=", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        // Assert
        roslynComponentProjects.ShouldBeEmpty();
        domainProjects.Length.ShouldBe(2);
        domainProjectsWithErrorClassRule.ShouldBe(domainProjects);
        rootBuildProperties.ShouldContain("<PackageReference Include=\"PandaBear.SharedKernel.Style.Analyzers\" PrivateAssets=\"all\" />", StringComparison.Ordinal);
        integrationEventSuffixSettings.ShouldBe(["dotnet_diagnostic.SKSTYLE022.severity=warning"]);
        errorClassSuffixSettings.ShouldBeEmpty();
    }
}
