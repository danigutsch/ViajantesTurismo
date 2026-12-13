using SharedKernel.Blazor;
using SharedKernel.Testing;
using CatalogContractConstants = ViajantesTurismo.Catalog.Contracts.Application.ContractConstants;
using UploadImage = ViajantesTurismo.Management.Web.Components.Pages.Catalog.UploadImage;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class UploadImageDescriptionTests : BunitContext
{
    private readonly FakeCatalogToursApiClient catalogApi = new();

    public UploadImageDescriptionTests()
    {
        Services.AddUiFailureReporting();
        Services.AddSingleton<ICatalogToursApiClient>(catalogApi);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(CatalogContractConstants.MaxAltTextLength + 1)]
    public async Task An_image_without_a_usable_description_is_not_uploaded(int descriptionLength)
    {
        // Arrange
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = new FakeBrowserFile([0x01], "river.webp", "image/webp");
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("input[name='imageDescription']").ChangeAsync(new string('d', descriptionLength));

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldBe("Enter an image description before uploading.");
        catalogApi.UploadTourImageCallCount.ShouldBe(0);
        file.MaximumAllowedSize.ShouldBeNull();
    }

    [Fact]
    public async Task A_file_without_a_name_is_refused_when_selected()
    {
        // Arrange
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var unnamed = new FakeBrowserFile([0x01], " ", "image/webp");

        // Act
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([unnamed])));

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldBe("Select an image file with a name.");
        catalogApi.UploadTourImageCallCount.ShouldBe(0);
    }
}
