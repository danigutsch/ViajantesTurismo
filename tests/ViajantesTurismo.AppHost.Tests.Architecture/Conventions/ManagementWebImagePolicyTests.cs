using System.Text.RegularExpressions;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>
/// Guards the Management Web content security policy against a remote source: every directive admits the site, a nonce or a
/// <c>data:</c> URI only, and the flag stylesheet that the policy once admitted from a content delivery network is the copy
/// under <c>wwwroot</c>.
/// </summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed partial class ManagementWebImagePolicyTests
{
    private const string LocalFlagStylesheet = """href="@Assets["lib/flag-icons/css/flag-icons.min.css"]" """;

    private static readonly string[] LocalSources = ["'self'", "'none'", "'nonce-{nonce}'", "data:"];

    [Fact]
    public void The_image_policy_admits_the_site_and_data_uris_only()
    {
        // Arrange
        var headers = File.ReadAllText(Path.Combine(ManagementWebSource.Folder(), "ManagementWebSecurityHeaders.cs"));

        // Act
        var imageSources = ImageSources().Match(headers).Groups["sources"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        // Assert
        imageSources.ShouldBe(["'self'", "data:"]);
    }

    [Fact]
    public void No_directive_of_the_policy_names_a_remote_source()
    {
        // Arrange
        var headers = File.ReadAllText(Path.Combine(ManagementWebSource.Folder(), "ManagementWebSecurityHeaders.cs"));

        // Act
        var policy = Policy().Match(headers);
        var remoteSources = policy.Groups["policy"].Value
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(static directive => directive.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(source => $"{directive.Split(' ')[0]} {source}"))
            .Where(static entry => !LocalSources.Contains(entry.Split(' ')[1], StringComparer.Ordinal))
            .ToArray();

        // Assert
        policy.Success.ShouldBeTrue();
        remoteSources.ShouldBeEmpty();
    }

    [Fact]
    public void The_flag_stylesheet_is_the_copy_served_by_the_site()
    {
        // Arrange
        var markup = File.ReadAllText(Path.Combine(ManagementWebSource.Folder(), "Components", "App.razor"));

        // Act
        var links = FlagStylesheetLink().Matches(markup).Select(static match => match.Value).ToArray();

        // Assert
        links.ShouldHaveSingleItem().ShouldContain(LocalFlagStylesheet, StringComparison.Ordinal);
    }

    [GeneratedRegex("""<link\b[^>]*flag-icons[^>]*>""", RegexOptions.CultureInvariant)]
    private static partial Regex FlagStylesheetLink();

    [GeneratedRegex("""img-src\s+(?<sources>[^;"]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex ImageSources();

    [GeneratedRegex("""const\s+string\s+ContentSecurityPolicy\s*=\s*"(?<policy>[^"]+)";""", RegexOptions.CultureInvariant)]
    private static partial Regex Policy();
}
