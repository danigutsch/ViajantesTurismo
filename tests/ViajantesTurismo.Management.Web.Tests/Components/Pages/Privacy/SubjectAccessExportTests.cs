using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Privacy;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Privacy;

/// <summary>Protects a customer's right to a complete copy of the data held about them.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class SubjectAccessExportTests : BunitContext
{
    [Fact]
    public async Task The_export_shows_every_value_of_the_customer_profile()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Access", "Verified")) { ExportPayload = SubjectRequestsTestData.CompleteExport };
        var page = Render<SubjectRequests>();
        var profile = JsonNode.Parse(SubjectRequestsTestData.CompleteExport).ShouldNotBeNull()["customer"].ShouldNotBeNull().AsObject();
        string[] values = [.. profile.Where(field => field.Value?.GetValueKind() is JsonValueKind.String or JsonValueKind.Number).Select(field => $"{field.Value}")];

        // Act
        await page.Find("button:contains('Deliver export')").ClickAsync();

        // Assert
        var shown = page.Find("section[aria-label='Access export']").TextContent;
        values.Length.ShouldBe(26);
        values.Where(value => !shown.Contains(value, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_export_can_be_saved_as_a_file_with_the_same_data()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Access", "Verified")) { ExportPayload = SubjectRequestsTestData.CompleteExport };
        var page = Render<SubjectRequests>();

        // Act
        await page.Find("button:contains('Deliver export')").ClickAsync();

        // Assert
        const string prefix = "data:application/json;base64,";
        var link = page.Find("section[aria-label='Access export'] a[download]");
        link.GetAttribute("download").ShouldBe($"subject-access-export-{SubjectRequestsScenario.CaseId}.json");
        var href = link.GetAttribute("href").ShouldNotBeNull();
        href.ShouldStartWith(prefix, StringComparison.Ordinal);
        var saved = JsonSerializer.Deserialize<GetSubjectAccessExportDto>(Encoding.UTF8.GetString(Convert.FromBase64String(href[prefix.Length..])), JsonSerializerOptions.Web).ShouldNotBeNull();
        saved.Customer.ShouldBe(JsonSerializer.Deserialize<GetSubjectAccessExportDto>(SubjectRequestsTestData.CompleteExport, JsonSerializerOptions.Web).ShouldNotBeNull().Customer);
    }
}
