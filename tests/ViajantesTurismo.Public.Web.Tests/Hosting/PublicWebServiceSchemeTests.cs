namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebServiceSchemeTests
{
    [Fact]
    public async Task Production_host_resolves_service_names_to_https_only_by_default()
    {
        // Arrange
        await using var factory = PublicWebTestHost.CreateFactory(
            environment: "Production",
            canonicalOrigin: "https://public.example.test");

        // Act
        var (allowAllSchemes, allowedSchemes) = PublicWebTestHost.ReadServiceSchemes(factory);

        // Assert
        allowAllSchemes.ShouldBeFalse();
        allowedSchemes.ShouldBe(["https"]);
    }

    [Fact]
    public async Task Production_host_resolves_service_names_to_the_schemes_the_deployment_lists()
    {
        // Arrange
        var configuration = new Dictionary<string, string?>
        {
            ["ServiceDefaults:AllowedServiceSchemes:0"] = "https",
            ["ServiceDefaults:AllowedServiceSchemes:1"] = "http"
        };
        await using var factory = PublicWebTestHost.CreateFactory(
            environment: "Production",
            canonicalOrigin: "https://public.example.test",
            configuration: configuration);

        // Act
        var (allowAllSchemes, allowedSchemes) = PublicWebTestHost.ReadServiceSchemes(factory);

        // Assert
        allowAllSchemes.ShouldBeFalse();
        allowedSchemes.ShouldBe(["https", "http"]);
    }
}
