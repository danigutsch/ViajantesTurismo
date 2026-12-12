using System.Text.Json;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Checks that every repository MCP server starts a pinned local tool and carries no endpoint or environment.</summary>
public sealed class McpLauncherTests
{
    private const string ToolManifest =
        """
        {
          "tools": {
            "example.pinned": { "version": "1.0.0", "commands": ["pinned"], "rollForward": false },
            "example.floating": { "version": "1.0.0", "commands": ["floating"], "rollForward": true }
          }
        }
        """;

    [Theory]
    [InlineData(".mcp.json", "mcpServers")]
    [InlineData(".vscode/mcp.json", "servers")]
    [InlineData("opencode.json", "mcp")]
    public void Every_repository_server_starts_a_pinned_local_tool(string configurationFile, string serversProperty)
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");

        // Act
        var violations = McpLauncherPolicy.FindViolations(root, configurationFile, serversProperty);

        // Assert
        violations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""{ "command": "dotnet", "args": ["tool", "run", "pinned", "--", "serve"] }""")]
    [InlineData("""{ "type": "stdio", "command": "dotnet", "args": ["pinned", "serve"] }""")]
    [InlineData("""{ "type": "local", "command": ["dotnet", "pinned", "serve"], "enabled": false, "timeout": 1000 }""")]
    public void Accepts_a_pinned_local_tool_in_each_client_format(string server)
    {
        // Arrange
        using var servers = JsonDocument.Parse($$"""{ "sample": {{server}} }""");
        using var tools = JsonDocument.Parse(ToolManifest);

        // Act
        var violations = McpLauncherPolicy.FindViolations(servers.RootElement, tools.RootElement);

        // Assert
        violations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""{ "command": "npx", "args": ["some-package"] }""", "must start with 'dotnet'")]
    [InlineData("""{ "command": "pinned", "args": ["serve"] }""", "must start with 'dotnet'")]
    [InlineData("""{ "command": ["dotnet", "unlisted", "serve"] }""", "'unlisted' is not a command")]
    [InlineData("""{ "command": "dotnet", "args": ["tool", "run", "floating"] }""", "'floating' is not a command")]
    [InlineData("""{ "command": "dotnet", "args": ["run", "--project", "tools/Server"] }""", "'run' is not a command")]
    [InlineData("""{ "command": "dotnet" }""", "names no tool command")]
    [InlineData("""{ "command": "dotnet", "args": ["pinned", 5] }""", "must be strings")]
    [InlineData("""{ "type": "remote", "url": "https://mcp.invalid/" }""", "'url'")]
    [InlineData("""{ "type": "http", "command": "dotnet", "args": ["pinned"] }""", "type 'http'")]
    [InlineData("""{ "type": 5, "command": "dotnet", "args": ["pinned"] }""", "type '5'")]
    [InlineData("""{ "command": "dotnet", "args": ["pinned"], "env": { "TOKEN": "value" } }""", "'env'")]
    [InlineData("""{ "command": ["dotnet", "pinned"], "environment": { "TOKEN": "value" } }""", "'environment'")]
    [InlineData("""{ "command": "dotnet", "args": ["pinned"], "envFile": ".env" }""", "'envFile'")]
    [InlineData("""{ "command": "dotnet", "args": ["pinned"], "headers": { "Authorization": "value" } }""", "'headers'")]
    [InlineData("""{ "command": "dotnet", "args": ["pinned", "--endpoint", "https://service.invalid"] }""", "names an endpoint")]
    [InlineData("""["dotnet", "pinned"]""", "must be an object")]
    public void Reports_a_launcher_outside_the_pinned_local_tools(string server, string expectedViolation)
    {
        // Arrange
        using var servers = JsonDocument.Parse($$"""{ "sample": {{server}} }""");
        using var tools = JsonDocument.Parse(ToolManifest);

        // Act
        var violations = McpLauncherPolicy.FindViolations(servers.RootElement, tools.RootElement);

        // Assert
        violations.ShouldContain(violation => violation.StartsWith("sample", StringComparison.Ordinal)
            && violation.Contains(expectedViolation, StringComparison.Ordinal));
    }
}
