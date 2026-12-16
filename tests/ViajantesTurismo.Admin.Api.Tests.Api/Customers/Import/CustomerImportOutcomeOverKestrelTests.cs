using System.Text;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.MalwareScanning;
using SharedKernel.Testing;
using SharedKernel.Testing.MalwareScanning;
using ViajantesTurismo.Admin.Contracts.Application;
using SharedKernel.Testing.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Customers.Import;

/// <summary>Covers which outcome an import attempt is recorded under when nothing was imported or the upload was refused.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
public sealed class CustomerImportOutcomeOverKestrelTests
{
    [Fact]
    public async Task An_upload_the_scanner_rejects_is_an_invalid_file_recorded_as_rejected()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        const string route = CustomerImportKestrelScenario.ImportRoute;
        var scanner = TestMalwareScanner.Returning(MalwareScanStatus.Rejected);
        await using var scenario = CustomerImportKestrelScenario.Start(
            route,
            host => host.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<IMalwareScanner>(scanner))));
        using var metrics = scenario.RecordMetrics();
        using var form = new MultipartFormDataContent();
        form.Add(MultipartPayload.FilePart(Encoding.UTF8.GetBytes(CustomerImportKestrelScenario.ValidCsv), ContractConstants.CustomerImportTextCsvContentType), "file", "customers.csv");

        // Act
        using var response = await scenario.Client.PostAsync(new Uri(route, UriKind.Relative), form, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        body.ShouldContain("Invalid customer import file.", StringComparison.Ordinal);
        var (_, _, tags) = metrics.MeasurementsOf("admin.customer_import.attempts").ShouldHaveSingleItem();
        tags.ShouldContain(new KeyValuePair<string, object?>("import.outcome", "rejected"));
        scenario.Store.AllCustomers.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_import_whose_only_customer_already_exists_reports_the_conflict_and_is_recorded_as_rejected()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        const string route = CustomerImportKestrelScenario.ImportRoute;
        await using var scenario = CustomerImportKestrelScenario.Start(route);
        scenario.Store.SeedEmail("ana@example.com");
        using var metrics = scenario.RecordMetrics();
        using var form = new MultipartFormDataContent();
        form.Add(MultipartPayload.FilePart(Encoding.UTF8.GetBytes(CustomerImportKestrelScenario.ValidCsv), ContractConstants.CustomerImportTextCsvContentType), "file", "customers.csv");

        // Act
        using var response = await scenario.Client.PostAsync(new Uri(route, UriKind.Relative), form, ct);
        var result = await response.Content.ReadFromJsonAsync<ImportResultDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var imported = result.ShouldNotBeNull();
        imported.SuccessCount.ShouldBe(0);
        imported.ErrorCount.ShouldBe(0);
        imported.Conflicts.ShouldNotBeNull().ShouldHaveSingleItem();
        var (_, _, tags) = metrics.MeasurementsOf("admin.customer_import.attempts").ShouldHaveSingleItem();
        tags.ShouldContain(new KeyValuePair<string, object?>("import.outcome", "rejected"));
        scenario.Store.AllCustomers.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_upload_with_an_unreadable_content_type_is_refused_before_scanning()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        const string route = CustomerImportKestrelScenario.ImportRoute;
        await using var scenario = CustomerImportKestrelScenario.Start(route);
        using var metrics = scenario.RecordMetrics();
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(Encoding.UTF8.GetBytes(CustomerImportKestrelScenario.ValidCsv));
        file.Headers.TryAddWithoutValidation("Content-Type", "not a media type").ShouldBeTrue();
        form.Add(file, "file", "customers.csv");

        // Act
        using var response = await scenario.Client.PostAsync(new Uri(route, UriKind.Relative), form, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        scenario.ScanProbe.Recorder.CallCount.ShouldBe(0);
        var (_, _, tags) = metrics.MeasurementsOf("admin.customer_import.attempts").ShouldHaveSingleItem();
        tags.ShouldContain(new KeyValuePair<string, object?>("import.outcome", "rejected"));
        scenario.Store.AllCustomers.ShouldBeEmpty();
    }
}
