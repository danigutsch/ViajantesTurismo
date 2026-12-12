using System.Text.Json;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Verifies that repository MCP servers start pinned local tools without endpoints or environment values.</summary>
internal static class McpLauncherPolicy
{
    private const string Host = "dotnet";
    private static readonly string[] LocalTypes = ["local", "stdio"];
    private static readonly string[] ForbiddenProperties = ["url", "headers", "env", "environment", "envFile"];

    /// <summary>Returns the launcher violations of one repository MCP client configuration.</summary>
    internal static string[] FindViolations(string repositoryRoot, string configurationFile, string serversProperty)
    {
        using var tools = JsonDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, ".config", "dotnet-tools.json")));
        using var configuration = JsonDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, configurationFile)));
        return FindViolations(configuration.RootElement.GetProperty(serversProperty), tools.RootElement);
    }

    /// <summary>Returns the launcher violations of a server map, given the local tool manifest.</summary>
    internal static string[] FindViolations(JsonElement servers, JsonElement toolManifest)
    {
        var pinnedCommands = toolManifest.GetProperty("tools").EnumerateObject()
            .Where(static tool => tool.Value.TryGetProperty("rollForward", out var rollForward) && rollForward.ValueKind == JsonValueKind.False)
            .SelectMany(static tool => tool.Value.GetProperty("commands").EnumerateArray())
            .Select(static command => command.GetString())
            .ToHashSet(StringComparer.Ordinal);

        var violations = new List<string>();
        foreach (var server in servers.EnumerateObject())
        {
            if (server.Value.ValueKind != JsonValueKind.Object)
            {
                violations.Add($"{server.Name} must be an object.");
                continue;
            }

            violations.AddRange(ForbiddenProperties.Where(property => server.Value.TryGetProperty(property, out _))
                .Select(property => $"{server.Name} must not set '{property}'; a repository server is a local process without endpoints or environment values."));
            if (server.Value.TryGetProperty("type", out var type)
                && (type.ValueKind != JsonValueKind.String || !LocalTypes.Contains(type.GetString(), StringComparer.Ordinal)))
            {
                violations.Add($"{server.Name} has type '{type}'; use a local stdio process.");
            }

            var violation = FindCommandViolation(server.Value, pinnedCommands);
            if (violation is not null)
            {
                violations.Add($"{server.Name} {violation}");
            }
        }

        return [.. violations];
    }

    private static string? FindCommandViolation(JsonElement server, HashSet<string?> pinnedCommands)
    {
        IEnumerable<JsonElement> elements = [];
        if (server.TryGetProperty("command", out var command))
        {
            elements = command.ValueKind == JsonValueKind.Array ? command.EnumerateArray() : [command];
        }

        if (server.TryGetProperty("args", out var arguments))
        {
            elements = elements.Concat(arguments.ValueKind == JsonValueKind.Array ? arguments.EnumerateArray() : [arguments]);
        }

        var tokens = elements.ToArray();
        if (tokens.Any(static token => token.ValueKind != JsonValueKind.String))
        {
            return "command and args must be strings.";
        }

        var invocation = tokens.Select(static token => token.GetString()!).ToArray();
        if (invocation.Length == 0 || invocation[0] != Host)
        {
            return $"must start with '{Host}' so that the local tool manifest selects the version.";
        }

        var tool = invocation.Skip(invocation is [_, "tool", "run", ..] ? 3 : 1).FirstOrDefault();
        if (tool is null)
        {
            return "names no tool command.";
        }

        if (!pinnedCommands.Contains(tool))
        {
            return $"starts '{tool}', but '{tool}' is not a command of a tool pinned without roll-forward in .config/dotnet-tools.json.";
        }

        return invocation.Any(static token => token.Contains("://", StringComparison.Ordinal))
            ? "names an endpoint in its arguments."
            : null;
    }
}
