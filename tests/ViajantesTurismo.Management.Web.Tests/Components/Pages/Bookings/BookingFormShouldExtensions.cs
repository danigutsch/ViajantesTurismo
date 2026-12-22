using Microsoft.AspNetCore.Components;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Expectations that the booking forms share.</summary>
internal static class BookingFormShouldExtensions
{
    /// <summary>The notes box shows the text on three rows.</summary>
    public static void ShouldShowNotes<T>(this IRenderedComponent<T> cut, string notes)
        where T : IComponent
    {
        var notesTextArea = cut.Find("textarea#notes");
        notesTextArea.GetAttribute("value").ShouldBe(notes);
        notesTextArea.GetAttribute("rows").ShouldBe("3");
    }

    /// <summary>The discount choices are none, percentage and the absolute choice with the given label.</summary>
    public static void ShouldOfferDiscountTypes<T>(this IRenderedComponent<T> cut, string absoluteLabel)
        where T : IComponent
    {
        var options = cut.Find("select#discountType").QuerySelectorAll("option");
        options.Length.ShouldBe(3);
        options[0].TextContent.ShouldContain("No Discount", StringComparison.Ordinal);
        options[1].TextContent.ShouldContain("Percentage (0-100%)", StringComparison.Ordinal);
        options[2].TextContent.ShouldContain(absoluteLabel, StringComparison.Ordinal);
    }

    /// <summary>The first card about discounts has the title and the percent icon.</summary>
    public static void ShouldShowDiscountCard<T>(this IRenderedComponent<T> cut, string title)
        where T : IComponent
    {
        var discountCard = cut.FindAll(".card").First(card => card.TextContent.Contains("Discount", StringComparison.Ordinal));
        discountCard.QuerySelector(".card-title").ShouldNotBeNull().TextContent.ShouldContain(title, StringComparison.Ordinal);
        discountCard.InnerHtml.ShouldContain("bi-percent", StringComparison.Ordinal);
    }

    /// <summary>No label of a discount field is shown.</summary>
    public static void ShouldHaveNoDiscountFields<T>(this IRenderedComponent<T> cut)
        where T : IComponent
    {
        var labels = cut.FindAll("label");
        labels.ShouldNotContain(label => label.TextContent.Contains("Discount Percentage", StringComparison.Ordinal));
        labels.ShouldNotContain(label => label.TextContent.Contains("Discount Amount", StringComparison.Ordinal));
        labels.ShouldNotContain(label => label.TextContent.Contains("Discount Reason", StringComparison.Ordinal));
    }

    /// <summary>The form shows the percentage discount fields: its label, the amount, the 0-100 hint and the reason.</summary>
    public static void ShouldShowPercentageDiscount<T>(this IRenderedComponent<T> cut, string amount, string reason)
        where T : IComponent
    {
        var percentageLabel = cut.Find("label:contains('Discount Percentage')");
        _ = percentageLabel.ShouldNotBeNull();

        var discountAmountInput = cut.Find("input#discountAmount");
        discountAmountInput.GetAttribute("value").ShouldBe(amount);

        var helpText = cut.Find(".form-text:contains('Enter a value between 0 and 100')");
        _ = helpText.ShouldNotBeNull();

        var reasonTextArea = cut.Find("textarea#discountReason");
        reasonTextArea.GetAttribute("value").ShouldBe(reason);
    }

    /// <summary>The discount reason box explains what to write and how long it must be.</summary>
    public static void ShouldShowDiscountReasonGuidance<T>(this IRenderedComponent<T> cut)
        where T : IComponent
    {
        var reasonTextArea = cut.Find("textarea#discountReason");
        reasonTextArea.GetAttribute("placeholder").ShouldBe("e.g., Early bird discount, Loyalty customer, Group discount");
        reasonTextArea.GetAttribute("rows").ShouldBe("2");

        var helpText = cut.Find(".form-text:contains('Required for audit purposes')");
        helpText.TextContent.ShouldContain("10-500 characters", StringComparison.Ordinal);
    }

    /// <summary>The submit button is the primary button with the given text.</summary>
    public static void ShouldShowSubmitButton<T>(this IRenderedComponent<T> cut, string text)
        where T : IComponent
    {
        var submitButton = cut.Find("button[type='submit']");
        submitButton.TextContent.ShouldContain(text, StringComparison.Ordinal);
        submitButton.ClassName.ShouldContain("btn-primary", StringComparison.Ordinal);
    }

    /// <summary>The cancel button is a secondary button.</summary>
    public static void ShouldShowSecondaryCancelButton<T>(this IRenderedComponent<T> cut)
        where T : IComponent
    {
        var cancelButton = cut.Find("button[type='button']:contains('Cancel')");
        cancelButton.ClassName.ShouldContain("btn-secondary", StringComparison.Ordinal);
    }

    /// <summary>The submit button shows a small spinner.</summary>
    public static void ShouldShowSubmitSpinner<T>(this IRenderedComponent<T> cut)
        where T : IComponent
    {
        var spinner = cut.Find("button[type='submit']").QuerySelector(".spinner-border").ShouldNotBeNull();
        spinner.ClassName.ShouldContain("spinner-border-sm", StringComparison.Ordinal);
    }

    /// <summary>Neither the submit nor the cancel button can be used.</summary>
    public static void ShouldDisableSubmitAndCancel<T>(this IRenderedComponent<T> cut)
        where T : IComponent
    {
        var submitButton = cut.Find("button[type='submit']");
        var cancelButton = cut.Find("button[type='button']:contains('Cancel')");
        submitButton.HasAttribute("disabled").ShouldBeTrue();
        cancelButton.HasAttribute("disabled").ShouldBeTrue();
    }

    /// <summary>The tour is in the first column and the companion in the second.</summary>
    public static void ShouldPutTourAndCompanionInTwoColumns<T>(this IRenderedComponent<T> cut)
        where T : IComponent
    {
        var columns = cut.Find(".row").QuerySelectorAll(".col-md-6");
        columns.Length.ShouldBe(2);
        columns[0].TextContent.ShouldContain("Tour", StringComparison.Ordinal);
        columns[1].TextContent.ShouldContain("Companion", StringComparison.Ordinal);
    }
}
