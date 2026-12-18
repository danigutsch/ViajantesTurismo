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
    [InlineData(true, "#customerId")]
    [InlineData(false, "#companionId")]
    public async Task A_forged_choice_is_ignored(bool isPrincipal, string field)
    {
        // Arrange
        Guid? value = null;
        var changes = 0;
        var model = new TestFormModel();
        var editContext = new EditContext(model);
        var cut = Render<CustomerOptionPicker>(parameters => parameters
            .AddCascadingValue(editContext)
            .Add(picker => picker.IsPrincipal, isPrincipal)
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueChanged, EventCallback.Factory.Create<Guid?>(this, _ => changes++))
            .Add(picker => picker.ValueExpression, () => value));
        cut.WaitForAssertion(() => cut.Find(field).HasAttribute("disabled").ShouldBeFalse());

        // Act
        await cut.Find(field).ChangeAsync(new ChangeEventArgs { Value = "not-a-customer" });

        // Assert
        changes.ShouldBe(0);
        editContext.GetValidationMessages().ShouldBeEmpty();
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
        cut.WaitForAssertion(() => cut.Find(".option-picker__unavailable"));

        // Assert
        cut.Find(".option-picker__unavailable").TextContent.ShouldBe("Companion choices are unavailable.");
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
        failures.Reports.ShouldBe([(nameof(InvalidOperationException), "customers.companion-options.search.selection")]);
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

    [Fact]
    public async Task Selecting_a_choice_updates_the_value_and_reports_the_chosen_customer()
    {
        // Arrange
        var chosen = new GetCustomerOptionDto(Guid.NewGuid(), "Chosen", "Rider", "chosen@example.test", BikeTypeDto.Regular);
        customersApi.SetSearchCustomerOptionsHandler((_, _) => Task.FromResult(
            HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new GetCustomerOptionsDto([chosen], 1))));
        Guid? value = null;
        GetCustomerOptionDto? reported = null;
        var cut = Render<CustomerOptionPicker>(parameters => parameters
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueChanged, changed => value = changed)
            .Add(picker => picker.ValueExpression, () => value)
            .Add(picker => picker.ChoiceChanged, choice => reported = choice));
        cut.WaitForAssertion(() => cut.Find("#companionId").HasAttribute("disabled").ShouldBeFalse());

        // Act
        await cut.Find("#companionId").ChangeAsync(new ChangeEventArgs { Value = chosen.Id.ToString("D") });

        // Assert
        value.ShouldBe(chosen.Id);
        reported.ShouldBe(chosen);
    }

    [Theory]
    [InlineData("chosen@example.test", "Chosen Rider (chosen@example.test)")]
    [InlineData(null, "Chosen Rider")]
    public void A_choice_shows_its_email_address_only_when_the_search_returned_one(string? email, string expectedLabel)
    {
        // Arrange
        var chosen = new GetCustomerOptionDto(Guid.NewGuid(), "Chosen", "Rider", email, BikeTypeDto.Regular);
        customersApi.SetSearchCustomerOptionsHandler((_, _) => Task.FromResult(
            HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new GetCustomerOptionsDto([chosen], 1))));
        Guid? value = null;

        // Act
        var cut = Render<CustomerOptionPicker>(parameters => parameters
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueChanged, changed => value = changed)
            .Add(picker => picker.ValueExpression, () => value));

        // Assert
        cut.WaitForAssertion(() => cut.FindAll("option").Select(option => option.TextContent.Trim()).ShouldContain(expectedLabel));
    }

    [Fact]
    public async Task Clearing_the_choice_reports_no_customer()
    {
        // Arrange
        var chosen = new GetCustomerOptionDto(Guid.NewGuid(), "Chosen", "Rider", "chosen@example.test", BikeTypeDto.Regular);
        customersApi.SetSearchCustomerOptionsHandler((_, _) => Task.FromResult(
            HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new GetCustomerOptionsDto([chosen], 1))));
        Guid? value = chosen.Id;
        var calls = 0;
        GetCustomerOptionDto? reported = chosen;
        var cut = Render<CustomerOptionPicker>(parameters => parameters
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueChanged, changed => value = changed)
            .Add(picker => picker.ValueExpression, () => value)
            .Add(picker => picker.ChoiceChanged, choice =>
            {
                calls++;
                reported = choice;
            }));
        cut.WaitForAssertion(() => cut.Find("#companionId").HasAttribute("disabled").ShouldBeFalse());

        // Act
        await cut.Find("#companionId").ChangeAsync(new ChangeEventArgs { Value = string.Empty });

        // Assert
        value.ShouldBeNull();
        reported.ShouldBeNull();
        calls.ShouldBe(1);
    }

    [Fact]
    public async Task Typing_a_search_asks_for_matching_customers_without_the_excluded_principal()
    {
        // Arrange
        var excluded = Guid.NewGuid();
        var requests = new List<CustomerOptionSearchDto>();
        customersApi.SetSearchCustomerOptionsHandler((request, _) =>
        {
            requests.Add(request);
            return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new GetCustomerOptionsDto([], 0)));
        });
        Guid? value = null;
        var cut = Render<CustomerOptionPicker>(parameters => parameters
            .Add(picker => picker.ExcludedCustomerId, excluded)
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueExpression, () => value));
        cut.WaitForAssertion(() => cut.Find("#companionSearch").HasAttribute("disabled").ShouldBeFalse());

        // Act
        await cut.Find("#companionSearch").InputAsync(new ChangeEventArgs { Value = "ana" });

        // Assert
        cut.WaitForAssertion(() => requests.ShouldContain(request => request.Query == "ana" && request.ExcludedCustomerId == excluded));
    }
}
