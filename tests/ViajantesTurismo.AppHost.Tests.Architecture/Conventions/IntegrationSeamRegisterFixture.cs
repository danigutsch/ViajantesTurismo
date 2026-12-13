using ViajantesTurismo.AppHost.Tests.Architecture.Repository;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Builds a seam inventory and register for policy tests.</summary>
internal static class IntegrationSeamRegisterFixture
{
    private const string Register = "tests/SEAMS.md";

    /// <summary>A flowchart naming the suite, its SUT and its dependency mode.</summary>
    internal const string ValidDiagram = """
        ```mermaid
        flowchart LR
            suite["WebTests"] -->|test-server| sut["Web"]
        ```
        """;

    /// <summary>Creates one integration seam with the supplied Markdown rows and seam diagram.</summary>
    internal static TemporaryWorkspace Create(string rows, string diagram = ValidDiagram)
    {
        var workspace = new TemporaryWorkspace();
        workspace.WriteFile(".config/test-taxonomy.json", $$"""
            {
              "suites": [{
                "path": "tests/WebTests/WebTests.csproj",
                "register": "{{Register}}",
                "seams": [{
                  "sut": "src/Web/Web.csproj",
                  "type": "Integration",
                  "dependency": "test-server"
                }]
              }]
            }
            """);
        workspace.WriteFile(Register, $"""
            ## Integration and system test seams

            | Suite | SUT | Type | Dependency mode | Tested entry point |
            | --- | --- | --- | --- | --- |
            {rows}

            {diagram}

            ## Examples for other testing lanes

            | `OtherTests` | `Other` | `Unit` | `in-process` | Example |
            """);
        workspace.WriteFile("tests/WebTests/WebEndpointTests.cs", """
            using System.Net;
            using SharedKernel.Testing.Assertions;
            using EndpointTheory = Xunit.TheoryAttribute;

            public sealed class WebEndpointTests
            {
                [EndpointTheory]
                [Xunit.InlineData(200)]
                public void Reports_the_success_status(int status) => ((int)HttpStatusCode.OK).ShouldBe(status);
            }
            """);
        workspace.WriteFile("tests/OtherTests/OtherEndpointTests.cs", """
            using System.Net;
            using SharedKernel.Testing.Assertions;
            using Xunit;

            public sealed class OtherEndpointTests
            {
                [Fact]
                public void Reports_the_not_found_status()
                {
                    ((int)HttpStatusCode.NotFound).ShouldBe(404);
                }
            }
            """);
        return workspace;
    }
}
