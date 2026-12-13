using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class CustomerOptionPickerTests : BunitContext
{
    private readonly FakeCustomersApiClient customersApi = new();
    private readonly RecordingUiFailureReporter failures = new();

    public CustomerOptionPickerTests()
    {
        Services.AddSingleton<ICustomersApiClient>(customersApi);
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(failures);
    }

    [Theory]
    [InlineData(true, "#customerId", "Select a valid customer.")]
    [InlineData(false, "#companionId", "Select a valid companion.")]
    public async Task A_forged_choice_is_rejected_on_the_field(bool isPrincipal, string field, string expected)
    {
        // Arrange
        Guid? value = null;
        var model = new TestFormModel();
        var editContext = new EditContext(model);
        var cut = Render<CustomerOptionPicker>(parameters => parameters
            .AddCascadingValue(editContext)
            .Add(picker => picker.IsPrincipal, isPrincipal)
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueExpression, () => value));
        cut.WaitForAssertion(() => cut.Find(field).HasAttribute("disabled").ShouldBeFalse());

        // Act
        await cut.Find(field).ChangeAsync(new ChangeEventArgs { Value = "not-a-customer" });

        // Assert
        editContext.GetValidationMessages().ToArray().ShouldBe([expected]);
    }

    [Theory]
    [InlineData(true, "Customers could not be loaded for booking selection.")]
    [InlineData(false, "Customers could not be loaded for companion selection.")]
    public void A_refused_search_names_the_choice_that_is_unavailable(bool isPrincipal, string expected)
    {
        // Arrange
        Guid? value = null;
        customersApi.SetSearchCustomerOptionsHandler((_, _) => Task.FromResult(
            HttpOutcomeMapper.Status<GetCustomerOptionsDto>(HttpOutcomeKind.Forbidden, HttpStatusCode.Forbidden)));

        // Act
        var cut = Render<CustomerOptionPicker>(parameters => parameters
            .Add(picker => picker.IsPrincipal, isPrincipal)
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueExpression, () => value));
        cut.WaitForAssertion(() => cut.Find("[role='alert']"));

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldBe(expected);
        failures.Reports.ShouldBeEmpty();
    }

    [Fact]
    public void A_retained_selection_keeps_the_form_usable_when_the_search_is_unavailable()
    {
        // Arrange
        Guid? value = Guid.NewGuid();
        customersApi.SetSearchCustomerOptionsHandler((_, _) => Task.FromResult(
            HttpOutcomeMapper.Status<GetCustomerOptionsDto>(HttpOutcomeKind.TimedOut, HttpStatusCode.GatewayTimeout)));

        // Act
        var cut = Render<CustomerOptionPicker>(parameters => parameters
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueExpression, () => value)
            .Add(picker => picker.SavedSelectionLabel, "Saved Companion")
            .Add(picker => picker.UnavailableMessage, "Companion choices are unavailable."));
        cut.WaitForAssertion(() => cut.Find(".text-warning"));

        // Assert
        cut.Find(".text-warning").TextContent.ShouldBe("Companion choices are unavailable.");
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Find($"#companionId option[value='{value}']").TextContent.ShouldBe("Saved Companion");
    }

    [Theory]
    [InlineData(true, "Selected customer")]
    [InlineData(false, "Selected companion")]
    public void A_selection_whose_details_cannot_be_read_keeps_a_neutral_label(bool isPrincipal, string expected)
    {
        // Arrange
        Guid? value = Guid.NewGuid();
        customersApi.SetSearchCustomerOptionsHandler((request, _) => string.IsNullOrEmpty(request.Query)
            ? Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new GetCustomerOptionsDto([], 0)))
            : Task.FromException<HttpOutcome<GetCustomerOptionsDto>>(new InvalidOperationException("customer index host leaked")));

        // Act
        var cut = Render<CustomerOptionPicker>(parameters => parameters
            .Add(picker => picker.IsPrincipal, isPrincipal)
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueExpression, () => value));
        cut.WaitForAssertion(() => failures.Reports.ShouldNotBeEmpty());

        // Assert
        failures.Reports.ShouldBe([(nameof(InvalidOperationException), "customers.companion-options.selection")]);
        cut.Find($"select option[value='{value}']").TextContent.ShouldBe(expected);
        cut.Markup.ShouldNotContain("customer index host leaked", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "Hydrated Rider (hydrated@example.test)")]
    [InlineData(false, "Hydrated Rider")]
    public void A_selection_outside_the_first_choices_is_read_by_its_identifier(bool showEmail, string expected)
    {
        // Arrange
        Guid? value = Guid.NewGuid();
        var selected = new GetCustomerOptionDto(value.Value, "Hydrated", "Rider", "hydrated@example.test", BikeTypeDto.Regular);
        customersApi.SetSearchCustomerOptionsHandler((request, _) => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK,
            string.IsNullOrEmpty(request.Query) ? new GetCustomerOptionsDto([], 0) : new GetCustomerOptionsDto([selected], 1))));

        // Act
        var cut = Render<CustomerOptionPicker>(parameters => parameters
            .Add(picker => picker.ShowEmail, showEmail)
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueExpression, () => value));

        // Assert
        cut.WaitForAssertion(() => cut.Find($"#companionId option[value='{value}']").TextContent.ShouldBe(expected));
        failures.Reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task Leaving_the_form_cancels_the_first_search_without_reporting_a_failure()
    {
        // Arrange
        var testCancellation = Xunit.TestContext.Current.CancellationToken;
        Guid? value = null;
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        customersApi.SetSearchCustomerOptionsHandler(async (_, ct) =>
        {
            started.SetResult(ct);
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new GetCustomerOptionsDto([], 0));
        });
        Render<CustomerOptionPicker>(parameters => parameters
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueExpression, () => value));
        var searchToken = await started.Task.WaitAsync(testCancellation);

        // Act
        await DisposeComponentsAsync();

        // Assert
        searchToken.IsCancellationRequested.ShouldBeTrue();
        failures.Reports.ShouldBeEmpty();
    }
}
