namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Builds small architecture metadata documents for the data ownership view.</summary>
internal static class ArchitectureCatalogTestData
{
    /// <summary>The repository-relative path of the architecture metadata.</summary>
    public const string MetadataPath = "docs/architecture/architecture-metadata.json";

    /// <summary>The repository-relative path of the generated data ownership view.</summary>
    public const string DataOwnershipPath = "docs/architecture/data-ownership.md";

    /// <summary>A data ownership view holding only the empty generated block.</summary>
    public const string EmptyDataOwnershipView = """
        # Data ownership

        <!-- generated:data-ownership:start -->
        <!-- generated:data-ownership:end -->

        """;

    private const string Valid = """
        {
          "schemaVersion": 1,
          "boundaries": { "internal": "Internal service boundary", "data": "Data trust boundary" },
          "lifecycle": { "implemented": "Implemented" },
          "dataClasses": { "personal": "Personal" },
          "tableRoles": { "domain": "Domain" },
          "services": [
            { "id": "ToursApi", "label": "Tours.Api", "boundary": "internal", "audiences": ["internal"], "state": "implemented" }
          ],
          "stores": [
            {
              "id": "ToursStore",
              "dbContext": null,
              "database": "tours-database",
              "owner": "Tours",
              "access": "read/write",
              "boundary": "data",
              "state": "implemented",
              "consumers": ["ToursApi"],
              "tables": [
                { "schema": "public", "name": "Tours", "role": "domain", "dataClasses": ["personal"] }
              ]
            }
          ]
        }
        """;

    /// <summary>Gets metadata with one service that reads and writes one store that has no DbContext.</summary>
    public static string ValidMetadata() => Valid;

    /// <summary>Gets the valid metadata with one fragment replaced, failing when the fragment is not present exactly once.</summary>
    public static string MetadataWith(string fragment, string replacement)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        ArgumentNullException.ThrowIfNull(replacement);

        var first = Valid.IndexOf(fragment, StringComparison.Ordinal);
        if (first < 0 || Valid.IndexOf(fragment, first + fragment.Length, StringComparison.Ordinal) >= 0)
        {
            throw new ArgumentException($"The fragment '{fragment}' must occur exactly once in the valid metadata.", nameof(fragment));
        }

        return Valid.Replace(fragment, replacement, StringComparison.Ordinal);
    }
}
