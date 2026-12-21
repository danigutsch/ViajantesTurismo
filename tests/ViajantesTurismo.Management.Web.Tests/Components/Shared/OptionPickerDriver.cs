namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

/// <summary>Renders the customer and tour pickers bound to a selected identifier.</summary>
internal static class OptionPickerDriver
{
    /// <summary>Renders the customer picker holding <paramref name="value" />; <paramref name="configure" /> adds what the case needs.</summary>
    public static IRenderedComponent<CustomerOptionPicker> RenderCustomerPicker(
        this BunitContext context,
        Guid? value,
        Action<ComponentParameterCollectionBuilder<CustomerOptionPicker>>? configure = null) =>
        context.Render<CustomerOptionPicker>(parameters =>
        {
            parameters.Add(picker => picker.Value, value)
                .Add(picker => picker.ValueExpression, () => value);
            configure?.Invoke(parameters);
        });

    /// <summary>Renders the tour picker holding <paramref name="value" />; <paramref name="configure" /> adds what the case needs.</summary>
    public static IRenderedComponent<TourOptionPicker> RenderTourPicker(
        this BunitContext context,
        Guid? value,
        Action<ComponentParameterCollectionBuilder<TourOptionPicker>>? configure = null) =>
        context.Render<TourOptionPicker>(parameters =>
        {
            parameters.Add(picker => picker.Value, value)
                .Add(picker => picker.ValueExpression, () => value);
            configure?.Invoke(parameters);
        });

    /// <summary>Waits until the control matching <paramref name="selector" /> is enabled.</summary>
    public static void WaitUntilEnabled<TComponent>(this IRenderedComponent<TComponent> picker, string selector)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        picker.WaitForState(() => !picker.Find(selector).HasAttribute("disabled"));
}
