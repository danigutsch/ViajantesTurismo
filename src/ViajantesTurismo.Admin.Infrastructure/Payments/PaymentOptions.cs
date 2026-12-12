using Microsoft.Extensions.Configuration;

namespace ViajantesTurismo.Admin.Infrastructure.Payments;

/// <summary>Payment workflow settings read from the <c>Payments</c> configuration section.</summary>
public sealed class PaymentOptions
{
    /// <summary>The configuration section that holds the payment workflow settings.</summary>
    public const string SectionName = "Payments";

    /// <summary>Gets whether the payment workflows are available.</summary>
    public bool Enabled
    {
        get; init;
    }

    /// <summary>Gets the time zone identifier that decides the business date of payment records.</summary>
    public string? BusinessTimeZone
    {
        get; init;
    }

    /// <summary>Reads the settings by key, so the binding stays compatible with trimming and Native AOT.</summary>
    /// <param name="configuration">The host configuration.</param>
    /// <returns>The payment workflow settings.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <c>Payments:Enabled</c> is not a Boolean.</exception>
    public static PaymentOptions Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(SectionName);
        return new PaymentOptions
        {
            Enabled = section.GetValue<bool>(nameof(Enabled)),
            BusinessTimeZone = section[nameof(BusinessTimeZone)]
        };
    }
}
