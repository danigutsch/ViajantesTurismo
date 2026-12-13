using SharedKernel.BuildingBlocks;
using SharedKernel.InputNormalization;
using SharedKernel.Results;
using static ViajantesTurismo.Admin.Domain.Customers.CustomerErrors;

namespace ViajantesTurismo.Admin.Domain.Customers;

/// <summary>
/// Defines the raw address values of a customer.
/// </summary>
/// <param name="Street">The street.</param>
/// <param name="Complement">The optional complement.</param>
/// <param name="Neighborhood">The neighborhood.</param>
/// <param name="PostalCode">The postal code.</param>
/// <param name="City">The city.</param>
/// <param name="State">The state.</param>
/// <param name="Country">The country.</param>
public sealed record AddressDefinition(
    string? Street,
    string? Complement,
    string? Neighborhood,
    string? PostalCode,
    string? City,
    string? State,
    string? Country)
{
    /// <summary>
    /// Creates the postal address of the customer. <see cref="PostalAddress"/> sanitizes every part and checks its length; a customer
    /// must also provide the neighborhood and the state, which the shared type leaves optional.
    /// </summary>
    /// <returns>
    /// A Result containing the address, whose neighborhood and state are present, or every invalid part under its customer field name.
    /// </returns>
    public Result<PostalAddress> ToPostalAddress()
    {
        var errors = new ValidationErrors();
        var address = PostalAddress.Create(Street, Complement, Neighborhood, PostalCode, City, State, Country);
        if (address.IsFailure)
        {
            AddPartErrors(errors, address.ErrorDetails.ValidationErrors!);
        }

        if (IsMissing(Neighborhood))
        {
            errors.Add(EmptyNeighborhood());
        }

        if (IsMissing(State))
        {
            errors.Add(EmptyState());
        }

        return errors.HasErrors ? errors.ToResult<PostalAddress>() : address;
    }

    /// <summary>
    /// Reports the <see cref="PostalAddress"/> failures under the customer field names, such as <c>PostalCode</c> for <c>postalCode</c>,
    /// because the customer import report names the CSV column of every error.
    /// </summary>
    private static void AddPartErrors(ValidationErrors errors, IReadOnlyDictionary<string, IReadOnlyList<string>> partErrors)
    {
        foreach (var (part, messages) in partErrors)
        {
            foreach (var message in messages)
            {
                errors.Add($"{char.ToUpperInvariant(part[0])}{part[1..]}", message);
            }
        }
    }

    /// <summary>Tells whether the value is blank after sanitizing; malformed text is present, and the shared type refuses it.</summary>
    private static bool IsMissing(string? value) =>
        value is null || (StringSanitizer.TrySanitize(value, out var sanitized) && string.IsNullOrEmpty(sanitized));
}
