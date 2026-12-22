namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

/// <summary>Renders the country picker bound to a stored value, and uses its list.</summary>
internal static class CountryPickerDriver
{
    /// <summary>Renders the picker showing <paramref name="stored" />.</summary>
    public static IRenderedComponent<CountryPicker> RenderCountryPicker(this BunitContext context, string stored) =>
        context.Render<CountryPicker>(parameters => parameters
            .Add(p => p.Value, stored)
            .Add(p => p.ValueExpression, () => stored));

    /// <summary>Renders an empty picker that reports the chosen value to <paramref name="chosen" />.</summary>
    public static IRenderedComponent<CountryPicker> RenderEmptyCountryPicker(this BunitContext context, Action<string?> chosen, bool bindCode = false)
    {
        var value = string.Empty;
        return context.Render<CountryPicker>(parameters => parameters
            .Add(p => p.BindCode, bindCode)
            .Add(p => p.Value, value)
            .Add(p => p.ValueExpression, () => value)
            .Add(p => p.ValueChanged, chosen));
    }

    /// <summary>Opens the list and searches it for <paramref name="text" />.</summary>
    public static void SearchCountries(this IRenderedComponent<CountryPicker> picker, string text)
    {
        picker.Find("button.form-select").Click();
        picker.Find("input[type='text']").Input(text);
    }
}
