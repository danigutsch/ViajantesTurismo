using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ViajantesTurismo.Architecture.Analyzers.Tests.Unit;

/// <summary>Builds compilations and runs analyzers for architecture analyzer tests.</summary>
internal static class AnalyzerTestHarness
{
    /// <summary>Assembly name of the Admin API service.</summary>
    public const string AdminApiAssemblyName = "ViajantesTurismo.Admin.Api";
    /// <summary>Assembly name of the Catalog API service.</summary>
    public const string CatalogApiAssemblyName = "ViajantesTurismo.Catalog.Api";

    private const string DefaultUsings = """
        using System;
        using System.Net.Http;
        using System.Threading.Tasks;
        using Demo;
        using ServiceCollection = Demo.ServiceCollection;
        using Microsoft.Extensions.DependencyInjection;
        using SharedKernel.Branding;
        using ViajantesTurismo.Resources;

        """;

    /// <summary>Compiles test source with the shared support source and throws if it has compiler errors.</summary>
    public static CSharpCompilation CreateCompilation(
        string source,
        string assemblyName = AdminApiAssemblyName,
        string path = "TestSource.cs",
        string supportSource = AnalyzerTestSupport.Source)
    {
        var compilation = SharedKernel.Testing.Roslyn.AnalyzerTestHarness.CreateCompilation(
            source,
            DefaultUsings,
            assemblyName: assemblyName,
            path: path);
        var supportTree = CSharpSyntaxTree.ParseText(
            supportSource,
            new CSharpParseOptions(LanguageVersion.Preview),
            path: "AnalyzerTestSupport.cs");
        var compilationWithSupport = compilation.AddSyntaxTrees(supportTree);
        var compilerErrors = compilationWithSupport.GetDiagnostics()
            .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToArray();

        if (compilerErrors.Length > 0)
        {
            throw new InvalidOperationException(
                $"Analyzer test source did not compile:{Environment.NewLine}"
                + string.Join(Environment.NewLine, compilerErrors.Select(static diagnostic => diagnostic.ToString())));
        }

        return compilationWithSupport;
    }

    /// <summary>Runs the production API HTTP analyzer over test source and returns its diagnostics.</summary>
    public static async Task<ImmutableArray<Diagnostic>> GetAnalyzerDiagnostics(
        string source,
        string assemblyName = AdminApiAssemblyName,
        string path = "TestSource.cs")
    {
        return await GetAnalyzerDiagnostics(new ProductionApiHttpAnalyzer(), source, assemblyName, path).ConfigureAwait(false);
    }

    /// <summary>Runs the given analyzer over test source and returns its diagnostics.</summary>
    public static async Task<ImmutableArray<Diagnostic>> GetAnalyzerDiagnostics(
        DiagnosticAnalyzer analyzer,
        string source,
        string assemblyName = AdminApiAssemblyName,
        string path = "TestSource.cs",
        AnalyzerConfigOptionsProvider? optionsProvider = null,
        string supportSource = AnalyzerTestSupport.Source)
    {
        var compilation = CreateCompilation(source, assemblyName, path, supportSource);
        var analyzerOptions = optionsProvider is null ? new AnalyzerOptions([]) : new AnalyzerOptions([], optionsProvider);
        var compilationOptions = new CompilationWithAnalyzersOptions(
            analyzerOptions,
            onAnalyzerException: null,
            concurrentAnalysis: true,
            logAnalyzerExecutionTime: false,
            reportSuppressedDiagnostics: false);
        var compilationWithAnalyzers = compilation.WithAnalyzers([analyzer], compilationOptions);

        return await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }
}
