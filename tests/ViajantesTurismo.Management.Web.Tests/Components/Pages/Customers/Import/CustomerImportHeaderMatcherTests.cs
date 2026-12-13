using System.Text;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Import;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

[TestScope(TestScope.Unit)]
public sealed class CustomerImportHeaderMatcherTests
{
    [Fact]
    public void AutoMatch_returns_exact_match_for_canonical_header()
    {
        var result = CustomerImportHeaderMatcher.AutoMatch(["FirstName", "Email"]);

        result.First(m => m.Field.Name == "FirstName").MatchedCsvHeader.ShouldBe("FirstName");
        result.First(m => m.Field.Name == "Email").MatchedCsvHeader.ShouldBe("Email");
    }

    [Fact]
    public void AutoMatch_is_caseinsensitive()
    {
        var result = CustomerImportHeaderMatcher.AutoMatch(["firstname", "LASTNAME", "eMaIl"]);

        result.First(m => m.Field.Name == "FirstName").MatchedCsvHeader.ShouldBe("firstname");
        result.First(m => m.Field.Name == "LastName").MatchedCsvHeader.ShouldBe("LASTNAME");
        result.First(m => m.Field.Name == "Email").MatchedCsvHeader.ShouldBe("eMaIl");
    }

    [Fact]
    public void AutoMatch_returns_null_for_unrecognized_headers()
    {
        var result = CustomerImportHeaderMatcher.AutoMatch(["UnknownCol", "AnotherUnknown"]);

        result.ShouldAllSatisfy(m => m.MatchedCsvHeader.ShouldBeNull());
    }

    [Fact]
    public void AutoMatch_returns_all_known_fields()
    {
        var result = CustomerImportHeaderMatcher.AutoMatch([]);

        result.Count.ShouldBe(CustomerImportHeaderMatcher.Fields.Count);
    }

    [Fact]
    public void AutoMatch_returns_null_match_for_unmatched_fields()
    {
        var result = CustomerImportHeaderMatcher.AutoMatch(["FirstName"]);

        var unmatched = result.Where(m => m.Field.Name != "FirstName");
        unmatched.ShouldAllSatisfy(m => m.IsAutoMatched.ShouldBeFalse());
    }

    [Fact]
    public void Fields_email_is_required()
    {
        var field = CustomerImportHeaderMatcher.Fields.First(f => f.Name == "Email");

        field.IsRequired.ShouldBeTrue();
    }

    [Fact]
    public void Fields_instagram_is_optional()
    {
        var field = CustomerImportHeaderMatcher.Fields.First(f => f.Name == "Instagram");

        field.IsRequired.ShouldBeFalse();
    }

    [Fact]
    public void Fields_allergies_is_optional()
    {
        var field = CustomerImportHeaderMatcher.Fields.First(f => f.Name == "Allergies");

        field.IsRequired.ShouldBeFalse();
    }

    [Fact]
    public void GetMappedHeaders_renames_a_case_insensitive_match_to_the_canonical_name()
    {
        // Arrange
        string[] headers = ["firstname", "lastname"];
        var mappings = CustomerImportHeaderMatcher.AutoMatch(headers);

        // Act
        var mapped = CustomerImportHeaderMatcher.GetMappedHeaders(headers, mappings, new Dictionary<string, string?>());

        // Assert
        mapped.ShouldBe(["FirstName", "LastName"]);
    }

    [Fact]
    public void GetMappedHeaders_applies_user_assignment_when_no_automatch()
    {
        // Arrange
        string[] headers = ["Full Name", "email_col"];
        var mappings = CustomerImportHeaderMatcher.AutoMatch(headers);
        var userMappings = new Dictionary<string, string?>
        {
            ["FirstName"] = "Full Name",
            ["Email"] = "email_col",
        };

        // Act
        var mapped = CustomerImportHeaderMatcher.GetMappedHeaders(headers, mappings, userMappings);

        // Assert
        mapped.ShouldBe(["FirstName", "Email"]);
    }

    [Fact]
    public void GetMappedHeaders_returns_null_when_canonical_and_unrecognized_headers_need_no_rewrite()
    {
        // Arrange
        string[] headers = ["FirstName", "SomeExtra", "Email"];
        var mappings = CustomerImportHeaderMatcher.AutoMatch(headers);

        // Act
        var mapped = CustomerImportHeaderMatcher.GetMappedHeaders(headers, mappings, new Dictionary<string, string?>());

        // Assert
        mapped.ShouldBeNull();
    }

    [Fact]
    public void GetMappedHeaders_returns_null_when_there_are_no_headers()
    {
        // Arrange
        var mappings = CustomerImportHeaderMatcher.AutoMatch([]);

        // Act
        var mapped = CustomerImportHeaderMatcher.GetMappedHeaders([], mappings, new Dictionary<string, string?>());

        // Assert
        mapped.ShouldBeNull();
    }

    [Fact]
    public void Confirmed_mapping_replaces_the_default_source_and_relabels_a_cleared_optional_field()
    {
        // Arrange
        string[] headers = ["FirstName", "AlternateName", "Instagram"];
        var mappings = CustomerImportHeaderMatcher.AutoMatch(headers);
        var userMappings = new Dictionary<string, string?>
        {
            ["FirstName"] = "AlternateName",
            ["Instagram"] = null,
        };

        // Act
        var mapped = CustomerImportHeaderMatcher.GetMappedHeaders(headers, mappings, userMappings);

        // Assert
        mapped.ShouldBe(["FirstName (unmapped)", "FirstName", "Instagram (unmapped)"]);
    }

    [Fact]
    public void A_match_cleared_by_the_advisor_relabels_the_canonical_header_instead_of_matching_it_again()
    {
        // Arrange
        string[] headers = ["Email", "E-mail"];
        CustomerImportFieldMapping[] mappings =
        [
            .. CustomerImportHeaderMatcher.AutoMatch(headers)
                .Select(mapping => mapping.Field.Name == CustomerImportFieldNames.Email ? mapping with { MatchedCsvHeader = null } : mapping),
        ];

        // Act
        var mapped = CustomerImportHeaderMatcher.GetMappedHeaders(headers, mappings, new Dictionary<string, string?>());

        // Assert
        mapped.ShouldBe(["Email (unmapped)", "E-mail"]);
    }

    [Fact]
    public void A_match_cleared_by_the_advisor_takes_the_confirmed_alternate_source()
    {
        // Arrange
        string[] headers = ["Email", "E-mail"];
        CustomerImportFieldMapping[] mappings =
        [
            .. CustomerImportHeaderMatcher.AutoMatch(headers)
                .Select(mapping => mapping.Field.Name == CustomerImportFieldNames.Email ? mapping with { MatchedCsvHeader = null } : mapping),
        ];
        var userMappings = new Dictionary<string, string?> { [CustomerImportFieldNames.Email] = "E-mail" };

        // Act
        var mapped = CustomerImportHeaderMatcher.GetMappedHeaders(headers, mappings, userMappings);

        // Assert
        mapped.ShouldBe(["Email (unmapped)", "Email"]);
    }

    [Fact]
    public void When_two_fields_select_one_source_the_later_field_names_it()
    {
        // Arrange
        string[] headers = ["FirstName", "Alias"];
        var mappings = CustomerImportHeaderMatcher.AutoMatch(headers);
        var userMappings = new Dictionary<string, string?>
        {
            [CustomerImportFieldNames.FirstName] = "Alias",
            [CustomerImportFieldNames.LastName] = "alias",
        };

        // Act
        var mapped = CustomerImportHeaderMatcher.GetMappedHeaders(headers, mappings, userMappings);

        // Assert
        mapped.ShouldBe(["FirstName (unmapped)", "LastName"]);
    }

    [Fact]
    public void Mapped_headers_rewrite_the_upload_and_preserve_data_rows()
    {
        // Arrange
        var bytes = Encoding.UTF8.GetBytes("firstname,lastname\njohn,doe\njane,smith\n");
        string[] headers = ["firstname", "lastname"];
        var mappedHeaders = CustomerImportHeaderMatcher.GetMappedHeaders(
            headers, CustomerImportHeaderMatcher.AutoMatch(headers), new Dictionary<string, string?>());

        // Act
        var (written, _) = new ImportCustomersCsvPayload(mappedHeaders).Prepare(bytes, []);

        // Assert
        var text = Encoding.UTF8.GetString(written.Span);
        text.ShouldBe("FirstName,LastName\njohn,doe\njane,smith\n");
    }

    [Fact]
    public void Mapped_headers_rewrite_a_header_only_file_without_a_newline()
    {
        // Arrange
        var bytes = Encoding.UTF8.GetBytes("firstname");
        string[] headers = ["firstname"];
        var mappedHeaders = CustomerImportHeaderMatcher.GetMappedHeaders(
            headers, CustomerImportHeaderMatcher.AutoMatch(headers), new Dictionary<string, string?>());

        // Act
        var (written, _) = new ImportCustomersCsvPayload(mappedHeaders).Prepare(bytes, []);

        // Assert
        var text = Encoding.UTF8.GetString(written.Span);
        text.ShouldStartWith("FirstName", StringComparison.Ordinal);
    }
}
