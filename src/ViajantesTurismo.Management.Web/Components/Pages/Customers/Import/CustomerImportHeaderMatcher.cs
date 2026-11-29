using SharedKernel.Tabular;

namespace ViajantesTurismo.Management.Web.Components.Pages.Customers.Import;

/// <summary>Matches CSV headers to customer import fields and rewrites the header row to canonical field names.</summary>
internal static class CustomerImportHeaderMatcher
{
    /// <summary>All customer import fields with their display names and whether each is required.</summary>
    public static IReadOnlyList<CustomerImportField> Fields
    {
        get;
    } =
    [
        new(CustomerImportFieldNames.FirstName, "First Name", true),
        new(CustomerImportFieldNames.LastName, "Last Name", true),
        new(CustomerImportFieldNames.Gender, "Gender", true),
        new(CustomerImportFieldNames.BirthDate, "Birth Date", true),
        new(CustomerImportFieldNames.Nationality, "Nationality", true),
        new(CustomerImportFieldNames.Occupation, "Occupation", true),
        new(CustomerImportFieldNames.NationalId, "National ID", true),
        new(CustomerImportFieldNames.IdNationality, "ID Nationality", true),
        new(CustomerImportFieldNames.Email, "Email", true),
        new(CustomerImportFieldNames.Mobile, "Mobile", true),
        new(CustomerImportFieldNames.Instagram, "Instagram", false),
        new(CustomerImportFieldNames.Facebook, "Facebook", false),
        new(CustomerImportFieldNames.Street, "Street", true),
        new(CustomerImportFieldNames.Complement, "Complement", false),
        new(CustomerImportFieldNames.Neighborhood, "Neighborhood", false),
        new(CustomerImportFieldNames.PostalCode, "Postal Code", true),
        new(CustomerImportFieldNames.City, "City", true),
        new(CustomerImportFieldNames.State, "State", true),
        new(CustomerImportFieldNames.Country, "Country", true),
        new(CustomerImportFieldNames.WeightKg, "Weight (kg)", true),
        new(CustomerImportFieldNames.HeightCentimeters, "Height (cm)", true),
        new(CustomerImportFieldNames.BikeType, "Bike Type", true),
        new(CustomerImportFieldNames.RoomType, "Room Type", true),
        new(CustomerImportFieldNames.BedType, "Bed Type", true),
        new(CustomerImportFieldNames.CompanionId, "Companion ID", false),
        new(CustomerImportFieldNames.EmergencyContactName, "Emergency Contact Name", true),
        new(CustomerImportFieldNames.EmergencyContactMobile, "Emergency Contact Mobile", true),
        new(CustomerImportFieldNames.Allergies, "Allergies", false),
        new(CustomerImportFieldNames.AdditionalInfo, "Additional Info", false),
    ];

    private static readonly string[] CanonicalHeaders = [.. Fields.Select(field => field.Name)];

    /// <summary>Matches each import field to a CSV header by case-insensitive name, leaving unmatched fields without a header.</summary>
    public static IReadOnlyList<CustomerImportFieldMapping> AutoMatch(IReadOnlyList<string> csvHeaders)
    {
        var matches = CsvHeaderMapping.Match(csvHeaders, CanonicalHeaders);
        return matches.Select((match, index) => new CustomerImportFieldMapping(Fields[index], match.SourceHeader)).ToList().AsReadOnly();
    }

    /// <summary>Resolves the effective header names once, returning null when no rewrite is necessary.</summary>
    /// <remarks>
    /// The field mappings are used as given, with user mappings taking precedence, so a match the advisor cleared stays
    /// cleared unless the user confirms a source. A canonical header that no field selects is relabeled as unmapped.
    /// </remarks>
    internal static IReadOnlyList<string>? GetMappedHeaders(
        IReadOnlyList<string> headers,
        IReadOnlyList<CustomerImportFieldMapping> fieldMappings,
        IReadOnlyDictionary<string, string?> userMappings)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(fieldMappings);
        ArgumentNullException.ThrowIfNull(userMappings);
        if (headers.Count == 0)
        {
            return null;
        }

        (string TargetHeader, string? SourceHeader)[] matches =
        [
            .. fieldMappings.Select(mapping => (mapping.Field.Name, userMappings.GetValueOrDefault(mapping.Field.Name, mapping.MatchedCsvHeader))),
        ];
        var headerRow = CsvDocument.Create(headers, []).Value;
        var mapped = CsvHeaderMapping.Remap(headerRow, matches, header => $"{header} (unmapped)");

        return ReferenceEquals(mapped, headerRow) ? null : mapped.Headers;
    }
}
