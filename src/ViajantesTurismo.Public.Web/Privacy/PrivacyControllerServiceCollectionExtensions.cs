namespace ViajantesTurismo.Public.Web.Privacy;

/// <summary>Registers the controller details of the privacy notice.</summary>
internal static class PrivacyControllerServiceCollectionExtensions
{
    /// <summary>
    /// Reads <see cref="PrivacyController"/> from configuration. Outside Development the host refuses to start until every detail
    /// is set, so a published notice never lacks the company it speaks for.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="environment">The host environment.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddPrivacyController(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var section = configuration.GetSection(PrivacyController.SectionName);
        services.AddOptions<PrivacyController>()
            .Configure(controller =>
            {
                controller.LegalName = section[nameof(PrivacyController.LegalName)];
                controller.TaxNumber = section[nameof(PrivacyController.TaxNumber)];
                controller.PostalAddress = section[nameof(PrivacyController.PostalAddress)];
                controller.Email = section[nameof(PrivacyController.Email)];
            })
            .Validate(
                controller => environment.IsDevelopment() || controller.IsComplete,
                $"Set {PrivacyController.SectionName}:{nameof(PrivacyController.LegalName)}, {nameof(PrivacyController.TaxNumber)}, "
                + $"{nameof(PrivacyController.PostalAddress)} and {nameof(PrivacyController.Email)} (an e-mail address) to the company the privacy notice names.")
            .ValidateOnStart();
        return services;
    }
}
