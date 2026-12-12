using Microsoft.AspNetCore.Components;
using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class HoldsPagePagingTests : BunitContext
{
    private readonly FakeDocumentsApiClient documentsApiClient = new();

    public HoldsPagePagingTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddUiFailureReporting();
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IDocumentsApiClient>(documentsApiClient);
        SetRendererInfo(new RendererInfo("Server", true));
    }

    [Fact]
    public async Task The_previous_page_can_be_requested_from_a_later_page()
    {
        // Arrange
        var released = DocumentHoldTestData.Create(released: true);
        documentsApiClient.OverviewHandler = query => DocumentHoldTestData.OverviewPage(
            [new GetDocumentHoldOverviewItemDto { LineageId = Guid.CreateVersion7(), Hold = released }], hasMore: query.Page == 1) with
        {
            Page = query.Page
        };
        var cut = Render<Holds>();
        var next = cut.FindAll("nav[aria-label='Holds pages'] button").ShouldHaveSingleItem(button => button.TextContent == "Next page");
        await next.ClickAsync();
        var laterPage = cut.Find("nav[aria-label='Holds pages'] span").TextContent;

        // Act
        var previous = cut.FindAll("nav[aria-label='Holds pages'] button").ShouldHaveSingleItem(button => button.TextContent == "Previous page");
        await previous.ClickAsync();

        // Assert
        laterPage.ShouldBe("Page 2");
        documentsApiClient.OverviewQueries.Select(query => query.Page).ToArray().ShouldBe([1, 2, 1]);
        cut.Find("nav[aria-label='Holds pages'] span").TextContent.ShouldBe("Page 1");
        cut.Find("tbody tr").TextContent.ShouldContain("reason CLAIM-CLOSED", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Clearing_the_basis_filter_queries_every_basis_again()
    {
        // Arrange
        var cut = Render<Holds>();
        await cut.Find("#holds-basis-filter").ChangeAsync(new ChangeEventArgs { Value = "LegalClaim" });

        // Act
        await cut.Find("#holds-basis-filter").ChangeAsync(new ChangeEventArgs { Value = null });

        // Assert
        documentsApiClient.OverviewQueries.Select(query => query.Basis).ToArray().ShouldBe([string.Empty, "LegalClaim", string.Empty]);
    }
}
