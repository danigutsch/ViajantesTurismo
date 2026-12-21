using ViajantesTurismo.Management.Web.Components.Pages.Bookings;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Named starting states of the booking forms: each renders a form with the lists a test does not care about left empty.</summary>
internal static class BookingFormRendering
{
    /// <summary>Renders the form that creates a booking on a tour page.</summary>
    public static IRenderedComponent<BookingCreateForm> RenderCreateForm(
        this BunitContext context,
        BookingFormModel model,
        GetTourDto? selectedTour = null,
        Action<ComponentParameterCollectionBuilder<BookingCreateForm>>? also = null) =>
        context.Render<BookingCreateForm>(parameters =>
        {
            parameters.Add(form => form.Model, model);
            if (selectedTour is not null)
            {
                parameters.Add(form => form.SelectedTour, selectedTour);
            }

            also?.Invoke(parameters);
        });

    /// <summary>Renders the form that edits a booking on a tour page.</summary>
    public static IRenderedComponent<BookingEditForm> RenderEditForm(
        this BunitContext context,
        BookingFormModel model,
        IEnumerable<GetCustomerDto>? customers = null,
        Action<ComponentParameterCollectionBuilder<BookingEditForm>>? also = null) =>
        context.Render<BookingEditForm>(parameters =>
        {
            parameters
                .Add(form => form.Model, model)
                .Add(form => form.Customers, [.. customers ?? []]);
            also?.Invoke(parameters);
        });

    /// <summary>Renders the form that edits a booking on a customer page, for a new customer unless one is given.</summary>
    public static IRenderedComponent<CustomerBookingEditForm> RenderCustomerEditForm(
        this BunitContext context,
        BookingFormModel model,
        IReadOnlyList<GetTourDto>? tours = null,
        IEnumerable<GetCustomerDto>? customers = null,
        Guid? currentCustomerId = null,
        Action<ComponentParameterCollectionBuilder<CustomerBookingEditForm>>? also = null) =>
        context.Render<CustomerBookingEditForm>(parameters =>
        {
            parameters
                .Add(form => form.Model, model)
                .Add(form => form.Tours, tours ?? [])
                .Add(form => form.Customers, [.. customers ?? []])
                .Add(form => form.CurrentCustomerId, currentCustomerId ?? Guid.NewGuid());
            also?.Invoke(parameters);
        });

    /// <summary>Renders the form that creates a booking on a customer page, for a new customer unless one is given.</summary>
    public static IRenderedComponent<CustomerBookingCreateForm> RenderCustomerCreateForm(
        this BunitContext context,
        BookingFormModel model,
        Guid? currentCustomerId = null,
        Action<ComponentParameterCollectionBuilder<CustomerBookingCreateForm>>? also = null) =>
        context.Render<CustomerBookingCreateForm>(parameters =>
        {
            parameters
                .Add(form => form.Model, model)
                .Add(form => form.CurrentCustomerId, currentCustomerId ?? Guid.NewGuid());
            also?.Invoke(parameters);
        });
}
