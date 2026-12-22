using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[TestScope(TestScope.Component)]
public class CustomerBookingEditFormTests : BunitContext
{
    [Fact]
    public void Renders_info_alert()
    {
        // Arrange
        var model = new BookingFormModel();

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        var alert = cut.Find(".alert.alert-info");
        alert.TextContent.ShouldContain("Tour and companion cannot be changed after booking creation", StringComparison.Ordinal);
        alert.InnerHtml.ShouldContain("bi-info-circle", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_tour_dropdown_as_disabled()
    {
        // Arrange
        var tours = new List<GetTourDto>
        {
            BuildTourDto(name: "Tour A", startDate: new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Unspecified)),
            BuildTourDto(name: "Tour B", startDate: new DateTime(2025, 7, 1, 0, 0, 0, DateTimeKind.Unspecified))
        };
        var model = new BookingFormModel { TourId = tours[0].Id };

        // Act
        var cut = this.RenderCustomerEditForm(model, tours);

        // Assert
        var tourSelect = cut.Find("select.form-select[disabled]");
        tourSelect.HasAttribute("disabled").ShouldBeTrue();
        var options = tourSelect.QuerySelectorAll("option");
        options.Length.ShouldBe(3);
        options[1].TextContent.ShouldContain("Tour A (01/06/2025)", StringComparison.Ordinal);
        options[2].TextContent.ShouldContain("Tour B (01/07/2025)", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_companion_dropdown_as_disabled()
    {
        // Arrange
        var currentCustomerId = Guid.NewGuid();
        var customers = new List<GetCustomerDto>
        {
            BuildCustomerDto(id: currentCustomerId, firstName: "Current", lastName: "Customer"),
            BuildCustomerDto(firstName: "Companion", lastName: "Person")
        };
        var model = new BookingFormModel { CompanionId = customers[1].Id };

        // Act
        var cut = this.RenderCustomerEditForm(model, customers: customers, currentCustomerId: currentCustomerId);

        // Assert
        var companionSelects = cut.FindAll("select.form-select[disabled]");
        var companionSelect = companionSelects[1];
        companionSelect.HasAttribute("disabled").ShouldBeTrue();
        var options = companionSelect.QuerySelectorAll("option");
        options.Length.ShouldBe(2);
        options[0].TextContent.ShouldBe("-- No Companion --");
        options.ShouldNotContain(o => o.TextContent.Contains("Current Customer", StringComparison.Ordinal));
        options.ShouldContain(o => o.TextContent.Contains("Companion Person", StringComparison.Ordinal));
    }

    [Fact]
    public void Companion_dropdown_excludes_current_customer()
    {
        // Arrange
        var currentCustomerId = Guid.NewGuid();
        var customers = new List<GetCustomerDto>
        {
            BuildCustomerDto(id: currentCustomerId, firstName: "Alice", lastName: "Brown"),
            BuildCustomerDto(firstName: "Bob", lastName: "Smith"),
            BuildCustomerDto(firstName: "Charlie", lastName: "Jones")
        };
        var model = new BookingFormModel();

        // Act
        var cut = this.RenderCustomerEditForm(model, customers: customers, currentCustomerId: currentCustomerId);

        // Assert
        var companionSelects = cut.FindAll("select.form-select[disabled]");
        var companionSelect = companionSelects[1];
        var options = companionSelect.QuerySelectorAll("option");
        options.Length.ShouldBe(3);
        options.ShouldNotContain(o => o.TextContent.Contains("Alice Brown", StringComparison.Ordinal));
        options.ShouldContain(o => o.TextContent.Contains("Bob Smith", StringComparison.Ordinal));
        options.ShouldContain(o => o.TextContent.Contains("Charlie Jones", StringComparison.Ordinal));
    }

    [Fact]
    public void Renders_notes_textarea()
    {
        // Arrange
        var model = new BookingFormModel { Notes = "Special dietary requirements" };

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        cut.ShouldShowNotes("Special dietary requirements");
    }

    [Fact]
    public void Renders_discount_card()
    {
        // Arrange
        var model = new BookingFormModel();

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        cut.ShouldShowDiscountCard("Discount");
    }

    [Fact]
    public void Renders_discounttype_dropdown()
    {
        // Arrange
        var model = new BookingFormModel();

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        cut.ShouldOfferDiscountTypes("Absolute Amount");
    }

    [Fact]
    public void Hides_discount_fields_when_discounttype_is_none()
    {
        // Arrange
        var model = new BookingFormModel { DiscountType = DiscountTypeDto.None };

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        cut.ShouldHaveNoDiscountFields();
    }

    [Fact]
    public void Shows_discount_percentage_fields_when_discounttype_is_percentage()
    {
        // Arrange
        var model = new BookingFormModel
        {
            DiscountType = DiscountTypeDto.Percentage,
            DiscountAmount = 15m,
            DiscountReason = "Early bird special"
        };

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        var percentageLabel = cut.Find("label:contains('Discount Percentage')");
        _ = percentageLabel.ShouldNotBeNull();

        var discountAmountInput = cut.Find("input#discountAmount");
        discountAmountInput.GetAttribute("value").ShouldBe("15");

        var helpText = cut.Find(".form-text:contains('Enter a value between 0 and 100')");
        _ = helpText.ShouldNotBeNull();

        var reasonTextArea = cut.Find("textarea#discountReason");
        reasonTextArea.GetAttribute("value").ShouldBe("Early bird special");
    }

    [Fact]
    public void Shows_discount_amount_fields_when_discounttype_is_absolute()
    {
        // Arrange
        var model = new BookingFormModel
        {
            DiscountType = DiscountTypeDto.Absolute,
            DiscountAmount = 100m,
            DiscountReason = "Group discount"
        };

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        var amountLabel = cut.Find("label:contains('Discount Amount')");
        _ = amountLabel.ShouldNotBeNull();
        amountLabel.TextContent.ShouldNotContain("Percentage", StringComparison.Ordinal);

        var discountAmountInput = cut.Find("input#discountAmount");
        discountAmountInput.GetAttribute("value").ShouldBe("100");

        var reasonTextArea = cut.Find("textarea#discountReason");
        reasonTextArea.GetAttribute("value").ShouldBe("Group discount");
    }

    [Fact]
    public void Renders_discount_reason_placeholder_and_help_text()
    {
        // Arrange
        var model = new BookingFormModel { DiscountType = DiscountTypeDto.Percentage };

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        cut.ShouldShowDiscountReasonGuidance();
    }

    [Fact]
    public void Renders_update_button()
    {
        // Arrange
        var model = new BookingFormModel();

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        cut.ShouldShowSubmitButton("Update Booking");
    }

    [Fact]
    public void Renders_cancel_button()
    {
        // Arrange
        var model = new BookingFormModel();

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        cut.ShouldShowSecondaryCancelButton();
    }

    [Fact]
    public void Update_button_shows_spinner_when_submitting()
    {
        // Arrange
        var model = new BookingFormModel();

        // Act
        var cut = this.RenderCustomerEditForm(model, also: parameters => parameters
            .Add(p => p.IsSubmitting, true));

        // Assert
        cut.ShouldShowSubmitSpinner();
    }

    [Fact]
    public void Buttons_are_disabled_when_submitting()
    {
        // Arrange
        var model = new BookingFormModel();

        // Act
        var cut = this.RenderCustomerEditForm(model, also: parameters => parameters
            .Add(p => p.IsSubmitting, true));

        // Assert
        cut.ShouldDisableSubmitAndCancel();
    }

    [Fact]
    public async Task OnCancel_is_called_when_cancel_button_is_clicked()
    {
        // Arrange
        var model = new BookingFormModel();
        var cancelCalled = false;

        var cut = this.RenderCustomerEditForm(model, also: parameters => parameters
            .Add(p => p.OnCancel, EventCallback.Factory.Create(this, () => cancelCalled = true)));

        // Act
        var cancelButton = cut.Find("button[type='button']:contains('Cancel')");
        await cancelButton.ClickAsync(new MouseEventArgs());

        // Assert
        cancelCalled.ShouldBeTrue();
    }

    [Fact]
    public void Renders_DataAnnotationsValidator()
    {
        // Arrange
        var model = new BookingFormModel();

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        var validator = cut.FindComponent<DataAnnotationsValidator>();
        _ = validator.ShouldNotBeNull();
    }

    [Fact]
    public void Preloads_model_values()
    {
        // Arrange
        var tour = BuildTourDto(name: "Selected Tour");
        var companion = BuildCustomerDto(firstName: "Companion", lastName: "Customer");
        var model = new BookingFormModel
        {
            TourId = tour.Id,
            CompanionId = companion.Id,
            Notes = "Preloaded notes",
            DiscountType = DiscountTypeDto.Percentage,
            DiscountAmount = 20m,
            DiscountReason = "Preloaded reason"
        };
        var tours = new List<GetTourDto> { tour };
        var customers = new List<GetCustomerDto> { companion };

        // Act
        var cut = this.RenderCustomerEditForm(model, tours, customers: customers);

        // Assert
        var tourSelect = cut.Find("select.form-select[disabled]");
        tourSelect.GetAttribute("value").ShouldBe(tour.Id.ToString());

        var notesTextArea = cut.Find("textarea#notes");
        notesTextArea.GetAttribute("value").ShouldBe("Preloaded notes");

        var discountTypeSelect = cut.Find("select#discountType");
        discountTypeSelect.GetAttribute("value").ShouldBe(nameof(DiscountTypeDto.Percentage));

        var discountAmountInput = cut.Find("input#discountAmount");
        discountAmountInput.GetAttribute("value").ShouldBe("20");

        var discountReasonTextArea = cut.Find("textarea#discountReason");
        discountReasonTextArea.GetAttribute("value").ShouldBe("Preloaded reason");
    }

    [Fact]
    public void Tour_and_companion_dropdowns_are_in_two_column_layout()
    {
        // Arrange
        var model = new BookingFormModel();

        // Act
        var cut = this.RenderCustomerEditForm(model);

        // Assert
        cut.ShouldPutTourAndCompanionInTwoColumns();
    }
}
