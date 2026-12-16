using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Privacy;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Privacy;

/// <summary>Protects a customer's data from an erasure that nobody confirmed.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class SubjectErasureConfirmationTests : BunitContext
{
    [Theory]
    [InlineData("Verified", "Request erasure", "/erasure")]
    [InlineData("AwaitingErasureApproval", "Approve erasure", "/erasure/approval")]
    public async Task An_erasure_is_sent_only_after_staff_confirm_the_named_customer(string status, string action, string route)
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Erasure", status));
        var page = Render<SubjectRequests>();

        // Act
        var erasing = page.Find($"section[aria-label='Requests'] button:contains('{action}')").ClickAsync();
        await page.WaitForElementAsync("[role='dialog']");
        var question = page.Find("[role='dialog']").TextContent;
        var sentBeforeConfirming = scenario.Actions.Count;
        await page.Find("[role='dialog'] .confirm-dialog__confirm--danger").ClickAsync();
        await erasing;

        // Assert
        question.ShouldContain("Ana Silva", StringComparison.Ordinal);
        question.ShouldContain(SubjectRequestsScenario.CustomerId, StringComparison.Ordinal);
        question.ShouldContain("cannot be undone", StringComparison.Ordinal);
        sentBeforeConfirming.ShouldBe(0);
        scenario.Actions.ShouldHaveSingleItem().Message.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldEndWith(route, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_cancelled_erasure_sends_nothing()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Erasure", "Verified"));
        var page = Render<SubjectRequests>();
        var erasing = page.Find("button:contains('Request erasure')").ClickAsync();
        await page.WaitForElementAsync("[role='dialog']");

        // Act
        await page.Find("[role='dialog'] button:contains('Cancel')").ClickAsync();
        await erasing;

        // Assert
        scenario.Actions.ShouldBeEmpty();
        page.FindAll("[role='dialog']").ShouldBeEmpty();
    }

    [Fact]
    public async Task An_erasure_is_not_offered_for_confirmation_while_the_customer_cannot_be_read()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Erasure", "Verified"));
        scenario.Customers.SetGetCustomerByIdOutcome(FakeApiClientOutcomes.TransportFailure<CustomerDetailsDto>());
        var page = Render<SubjectRequests>();

        // Act
        await page.Find("button:contains('Request erasure')").ClickAsync();

        // Assert
        scenario.Actions.ShouldBeEmpty();
        page.FindAll("[role='dialog']").ShouldBeEmpty();
        page.Find("[role='alert']").TextContent.ShouldContain("customer could not be read", StringComparison.Ordinal);
    }
}
