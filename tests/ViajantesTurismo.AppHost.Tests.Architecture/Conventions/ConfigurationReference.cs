namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Reads the production configuration tables of <c>docs/CONFIGURATION.md</c>.</summary>
internal sealed class ConfigurationReference
{
    private const string EnvironmentTableLead = "Environment variable form:";
    private const string RequiredSettingsLead = "What a deployment outside Development must set";
    private const string RulesLead = "Production configuration rules:";
    private readonly string _text;

    private ConfigurationReference(string text)
    {
        _text = text;
    }

    /// <summary>Gets the keys of the settings table, in document order, one per row.</summary>
    public IReadOnlyList<string> SettingKeys => RowKeys(_text[.._text.IndexOf(EnvironmentTableLead, StringComparison.Ordinal)]);

    /// <summary>Gets the keys of the environment variable table, in document order, one per row.</summary>
    public IReadOnlyList<string> EnvironmentVariableKeys => RowKeys(Between(EnvironmentTableLead, RequiredSettingsLead));

    /// <summary>Gets the text that states what a deployment outside Development must set before a service starts.</summary>
    public string RequiredSettings => Between(RequiredSettingsLead, RulesLead);

    /// <summary>Reads the configuration reference of the repository that contains the running tests.</summary>
    public static ConfigurationReference Read() => new(File.ReadAllText(
        Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), "docs", "CONFIGURATION.md")));

    private string Between(string start, string end)
    {
        var from = _text.IndexOf(start, StringComparison.Ordinal);
        return _text[from.._text.IndexOf(end, from, StringComparison.Ordinal)];
    }

    private static List<string> RowKeys(string tables) =>
    [
        .. tables.Split('\n')
            .Where(static line => line.StartsWith("| `", StringComparison.Ordinal))
            .Select(static line => line.Split('|')[1].Trim())
    ];
}
