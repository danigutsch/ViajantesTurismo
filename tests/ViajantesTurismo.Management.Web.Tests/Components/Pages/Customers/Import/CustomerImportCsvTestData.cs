using ViajantesTurismo.Management.Web.Components.Pages.Customers.Import;
namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>CSV builders for customer import tests using the canonical import header set.</summary>
internal static class CustomerImportCsvTestData
{
    /// <summary>Comma-joined canonical import field names.</summary>
    public static readonly string AllCanonicalHeaders =
        string.Join(",", CustomerImportHeaderMatcher.Fields.Select(importField => importField.Name));

    /// <summary>One placeholder value per canonical field, comma-joined.</summary>
    public static readonly string AllCanonicalValues =
        string.Join(",", CustomerImportHeaderMatcher.Fields.Select(_ => "v"));

    /// <summary>The canonical header row and one data row of placeholders.</summary>
    public static readonly string CanonicalCsv = AllCanonicalHeaders + "\n" + AllCanonicalValues;

    /// <summary>Builds a header plus one data row where only the email column is set and others are placeholders.</summary>
    public static string BuildCsvWithEmail(string email)
    {
        var values = CustomerImportHeaderMatcher.Fields
            .Select(field => field.Name.Equals(CustomerImportFieldNames.Email, StringComparison.OrdinalIgnoreCase) ? email : "v");

        return AllCanonicalHeaders + "\n" + string.Join(",", values);
    }

    /// <summary>Builds a header plus one data row using the given values by field name, placeholders elsewhere.</summary>
    public static string BuildCsvWithOverrides(IReadOnlyDictionary<string, string> valuesByField)
    {
        return AllCanonicalHeaders + "\n" + BuildCsvRow(valuesByField);
    }

    /// <summary>Builds the UTF-8 bytes of a header plus one data row using the given values by field name, placeholders elsewhere.</summary>
    public static byte[] BuildCsvBytes(IReadOnlyDictionary<string, string> valuesByField)
    {
        return System.Text.Encoding.UTF8.GetBytes(BuildCsvWithOverrides(valuesByField));
    }

    /// <summary>Builds a header plus one data row for <paramref name="email" /> whose first name is IncomingFirst and whose last name is IncomingLast.</summary>
    public static string BuildCsvWithIncomingNames(string email)
    {
        return BuildCsvWithOverrides(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["FirstName"] = "IncomingFirst",
            ["LastName"] = "IncomingLast",
            ["Email"] = email,
        });
    }

    /// <summary>Builds one data row in canonical column order, using the placeholder for fields not supplied.</summary>
    public static string BuildCsvRow(IReadOnlyDictionary<string, string> valuesByField)
    {
        var values = CustomerImportHeaderMatcher.Fields
            .Select(field => valuesByField.GetValueOrDefault(field.Name, "v"));

        return string.Join(",", values);
    }
}
