namespace ViajantesTurismo.MigrationService;

/// <summary>Registers the validated choice of who changes the application database schemas.</summary>
internal static class SchemaChangeDependencyInjection
{
    /// <summary>
    /// Binds <see cref="SchemaChangeOptions"/> from configuration over an environment default: the initializer owns
    /// schema changes in Development, the governed executor owns them everywhere else.
    /// </summary>
    public static IServiceCollection AddSchemaChangeOwnership(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<SchemaChangeOptions>()
            .Configure<IHostEnvironment>(static (options, environment) => options.Owner = environment.IsDevelopment()
                ? SchemaChangeOwner.RuntimeMigrations
                : SchemaChangeOwner.GovernedExecutor)
            .BindConfiguration(SchemaChangeOptions.SectionName)
            .Validate(
                static options => Enum.IsDefined(options.Owner),
                $"{SchemaChangeOptions.SectionName}:{nameof(SchemaChangeOptions.Owner)} must be "
                + $"{nameof(SchemaChangeOwner.GovernedExecutor)} or {nameof(SchemaChangeOwner.RuntimeMigrations)}.")
            .ValidateOnStart();
        return services;
    }
}
