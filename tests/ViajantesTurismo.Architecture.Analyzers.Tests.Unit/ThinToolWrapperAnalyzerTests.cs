using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using SharedKernel.Testing.Roslyn;

namespace ViajantesTurismo.Architecture.Analyzers.Tests.Unit;

public sealed class ThinToolWrapperAnalyzerTests
{
    private static readonly TestAnalyzerConfigOptionsProvider ToolOptions = new(
        ImmutableDictionary<string, string>.Empty.Add("build_property.ViajantesTurismoToolWrapper", "true"));

    [Theory]
    [InlineData("http.GetStringAsync(\"/items\")", "GetStringAsync")]
    [InlineData("http.GetFromJsonAsync<string>(\"/items\")", "GetFromJsonAsync")]
    [InlineData("invoker.SendAsync(new HttpRequestMessage(), default)", "SendAsync")]
    [InlineData("http.SendAsync(new HttpRequestMessage())", "SendAsync")]
    [InlineData("http.SendAsync(new HttpRequestMessage(), System.Threading.CancellationToken.None)", "SendAsync")]
    [InlineData("http.Send(new HttpRequestMessage())", "Send")]
    [InlineData("invoker.Send(new HttpRequestMessage(), default)", "Send")]
    [InlineData("http.GetAsync(\"/items\")", "GetAsync")]
    [InlineData("http.GetByteArrayAsync(\"/items\")", "GetByteArrayAsync")]
    [InlineData("http.GetStreamAsync(\"/items\")", "GetStreamAsync")]
    [InlineData("http.PostAsync(\"/items\", new StringContent(\"item\"))", "PostAsync")]
    [InlineData("http.PutAsync(\"/items\", new StringContent(\"item\"))", "PutAsync")]
    [InlineData("http.PatchAsync(\"/items\", new StringContent(\"item\"))", "PatchAsync")]
    [InlineData("http.DeleteAsync(\"/items\")", "DeleteAsync")]
    public async Task Tool_wrappers_delegate_direct_HTTP_requests_to_source_clients(string request, string methodName)
    {
        // Arrange
        var source = $$"""
            using System.Net.Http.Json;

            namespace Demo.Tools;

            internal static class Tool
            {
                public static void Run(HttpClient http, HttpMessageInvoker invoker)
                {
                    _ = {{request}};
                }
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(
            new ThinToolWrapperAnalyzer(), source, optionsProvider: ToolOptions);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe(ArchitectureDiagnosticIds.ToolWrapperHttp);
        diagnostic.GetMessage(CultureInfo.InvariantCulture).ShouldContain($"'{methodName}'", StringComparison.Ordinal);
        diagnostic.GetMessage(CultureInfo.InvariantCulture).ShouldContain("client in src", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tool_wrappers_can_configure_transport_and_invoke_a_source_client()
    {
        // Arrange
        const string source = """
            using System.IO;

            namespace Demo.Tools;

            internal static class Tool
            {
                public static void Run(ISourceClient client)
                {
                    using var transport = new HttpClient();
                    transport.BaseAddress = new Uri("https://example.invalid/");
                    var settings = File.ReadAllText("tool-settings.json");
                    _ = client.SendAsync(transport, settings);
                }
            }

            internal interface ISourceClient
            {
                Task SendAsync(HttpClient transport, string settings);
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(
            new ThinToolWrapperAnalyzer(), source, optionsProvider: ToolOptions);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task Source_projects_can_execute_HTTP_requests()
    {
        // Arrange
        const string source = """
            namespace Demo.Sources;

            internal static class SourceClient
            {
                public static Task<string> Read(HttpClient client)
                    => client.GetStringAsync("/items");
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(
            new ThinToolWrapperAnalyzer(), source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Executable_tool_wrappers_move_additional_implementation_types_to_source_projects(bool selected, bool topLevel)
    {
        // Arrange
        const string explicitEntryPoint = """
            using System;

            namespace Demo.Tools;

            internal static class Program
            {
                public static void Main(string[] arguments)
                {
                    var configuration = arguments.Length > 0 ? arguments[0] : string.Empty;
                    Console.WriteLine(configuration);
                }
            }
            """;
        const string topLevelEntryPoint = """
            using System;

            Console.WriteLine(args.Length);
            """;
        const string implementation = """
            internal static class RepositoryProjection
            {
                internal static int CountChanges(string[] changes) => changes.Length;
            }
            """;
        var source = (topLevel ? topLevelEntryPoint : explicitEntryPoint) + "\n" + implementation;
        var compilation = SharedKernel.Testing.Roslyn.AnalyzerTestHarness.CreateCompilation(source, string.Empty);
        var executable = compilation.WithOptions(compilation.Options.WithOutputKind(OutputKind.ConsoleApplication));
        var options = new AnalyzerOptions([], selected ? ToolOptions : new TestAnalyzerConfigOptionsProvider(null));

        // Act
        var diagnostics = await executable.WithAnalyzers([new ThinToolWrapperAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);

        // Assert
        if (selected)
        {
            var diagnostic = diagnostics.ShouldHaveSingleItem();
            diagnostic.Id.ShouldBe(ArchitectureDiagnosticIds.ToolWrapperImplementationType);
            diagnostic.GetMessage(CultureInfo.InvariantCulture).ShouldContain("RepositoryProjection", StringComparison.Ordinal);
        }
        else
        {
            diagnostics.ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Tool_wrappers_can_manage_transport_lifetime_without_sending_requests()
    {
        // Arrange
        const string source = """
            namespace Demo.Tools;

            internal static class Tool
            {
                public static void Run(HttpClient http, HttpMessageInvoker invoker)
                {
                    http.CancelPendingRequests();
                    invoker.Dispose();
                }
            }
            """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetAnalyzerDiagnostics(
            new ThinToolWrapperAnalyzer(), source, optionsProvider: ToolOptions);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void Initialize_requires_a_context()
    {
        // Arrange
        var analyzer = new ThinToolWrapperAnalyzer();

        // Act
        var exception = ShouldAssertionExtensions.ShouldThrow<ArgumentNullException>(() => analyzer.Initialize(null!));

        // Assert
        exception.ParamName.ShouldBe("context");
    }
}
