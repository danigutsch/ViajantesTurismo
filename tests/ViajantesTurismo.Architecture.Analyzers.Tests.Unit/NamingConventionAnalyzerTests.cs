using System.Globalization;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ViajantesTurismo.Architecture.Analyzers.Tests.Unit;

public sealed class NamingConventionAnalyzerTests
{
    private const string DomainAssembly = "ViajantesTurismo.Admin.Domain";

    private const string Support = """
        namespace SharedKernel.Messaging.IntegrationEvents
        {
            public interface IIntegrationEvent
            {
            }
        }

        namespace SharedKernel.Results
        {
            public readonly struct Result
            {
            }

            public readonly struct Result<T>
            {
            }
        }

        """;

    [Fact]
    public void Supported_diagnostics_are_the_integration_event_and_error_class_name_rules()
    {
        // Arrange
        var analyzer = new NamingConventionAnalyzer();

        // Act
        var diagnosticIds = analyzer.SupportedDiagnostics.Select(static descriptor => descriptor.Id);

        // Assert
        diagnosticIds.ShouldBe([ArchitectureDiagnosticIds.IntegrationEventName, ArchitectureDiagnosticIds.ErrorClassName]);
    }

    [Theory]
    [InlineData("public sealed record TourCreated(int Id) : IIntegrationEvent;")]
    [InlineData("public sealed class TourCreatedEvent : IIntegrationEvent { }")]
    [InlineData("public readonly struct TourCreated : IIntegrationEvent { }")]
    public async Task Concrete_integration_events_without_the_suffix_are_reported(string declaration)
    {
        // Arrange
        var source = $$"""
            {{Support}}
            namespace Demo.Events
            {
                using SharedKernel.Messaging.IntegrationEvents;

                {{declaration}}
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(new NamingConventionAnalyzer(), source);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe(ArchitectureDiagnosticIds.IntegrationEventName);
        diagnostic.GetMessage(CultureInfo.InvariantCulture).ShouldContain("IntegrationEvent", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Integration_events_with_the_suffix_and_non_event_types_are_not_reported()
    {
        // Arrange
        var source = $$"""
            {{Support}}
            namespace Demo.Events
            {
                using SharedKernel.Messaging.IntegrationEvents;

                public sealed record TourCreatedIntegrationEvent(int Id) : IIntegrationEvent;

                public abstract record BaseMessage : IIntegrationEvent;

                public sealed class TourCreatedHandler { }
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(new NamingConventionAnalyzer(), source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task Domain_static_classes_that_only_create_results_should_use_the_error_class_suffix()
    {
        // Arrange
        var source = $$"""
            {{Support}}
            namespace Demo.Tours
            {
                using SharedKernel.Results;

                public static class TourFailures
                {
                    public static Result NotFound() => default;

                    public static Result<int> Invalid(string reason) => default;
                }
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(new NamingConventionAnalyzer(), source, DomainAssembly);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe(ArchitectureDiagnosticIds.ErrorClassName);
        diagnostic.GetMessage(CultureInfo.InvariantCulture).ShouldContain("TourFailures", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Error_classes_with_the_suffix_and_mixed_static_classes_are_not_reported()
    {
        // Arrange
        var source = $$"""
            {{Support}}
            namespace Demo.Tours
            {
                using SharedKernel.Results;

                public static class TourErrors
                {
                    public static Result NotFound() => default;
                }

                public static class TourRules
                {
                    public static Result Check() => default;

                    public static bool IsOpen() => true;
                }

                public static class Empty
                {
                }
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(new NamingConventionAnalyzer(), source, DomainAssembly);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task Static_result_classes_outside_domain_assemblies_are_not_reported()
    {
        // Arrange
        var source = $$"""
            {{Support}}
            namespace Demo.Api
            {
                using SharedKernel.Results;

                public static class ApiFailures
                {
                    public static Result Failed() => default;
                }
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(new NamingConventionAnalyzer(), source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void Initialize_requires_a_context()
    {
        // Arrange
        var analyzer = new NamingConventionAnalyzer();

        // Act
        var exception = ShouldAssertionExtensions.ShouldThrow<ArgumentNullException>(() => analyzer.Initialize(null!));

        // Assert
        exception.ParamName.ShouldBe("context");
    }

    [Fact]
    public async Task Integration_events_are_reported_in_a_compilation_without_an_assembly_name()
    {
        // Arrange
        var source = $$"""
            {{Support}}
            namespace Demo.Events
            {
                using SharedKernel.Messaging.IntegrationEvents;

                public sealed class TourCreated : IIntegrationEvent { }
            }
            """;
        var compilation = AnalyzerTestHarness.CreateCompilation(source).WithAssemblyName(null);

        // Act
        var diagnostics = await compilation.WithAnalyzers([new NamingConventionAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);

        // Assert
        diagnostics.ShouldHaveSingleItem().Id.ShouldBe(ArchitectureDiagnosticIds.IntegrationEventName);
    }

    [Fact]
    public async Task Event_like_types_are_not_reported_when_the_integration_event_contract_is_not_referenced()
    {
        // Arrange
        const string source = """
            namespace Demo.Events
            {
                public interface IIntegrationEvent
                {
                }

                public sealed class TourCreated : IIntegrationEvent { }
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(new NamingConventionAnalyzer(), source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task Only_public_ordinary_methods_decide_whether_a_static_class_is_an_error_class()
    {
        // Arrange
        var source = $$"""
            {{Support}}
            namespace Demo.Tours
            {
                using SharedKernel.Results;

                public static class TourFailures
                {
                    private static readonly Result Cached;

                    static TourFailures()
                    {
                        Cached = default;
                    }

                    public static string Code => "tour";

                    public static Result NotFound() => Cached;

                    internal static bool IsKnown(string code) => code == Code;

                    private static string Describe() => Code;
                }
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(new NamingConventionAnalyzer(), source, DomainAssembly);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe(ArchitectureDiagnosticIds.ErrorClassName);
        diagnostic.GetMessage(CultureInfo.InvariantCulture).ShouldContain("TourFailures", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nested_static_classes_and_result_collection_factories_are_not_error_classes()
    {
        // Arrange
        var source = $$"""
            {{Support}}
            namespace Demo.Tours
            {
                using SharedKernel.Results;

                public static class TourRules
                {
                    public static bool IsOpen() => true;

                    public static class Failures
                    {
                        public static Result NotFound() => default;
                    }
                }

                public static class TourBatches
                {
                    public static Result[] None() => [];
                }
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(new NamingConventionAnalyzer(), source, DomainAssembly);

        // Assert
        diagnostics.ShouldBeEmpty();
    }
}
