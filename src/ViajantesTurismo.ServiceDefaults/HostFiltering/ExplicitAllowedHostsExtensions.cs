using JetBrains.Annotations;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ViajantesTurismo.ServiceDefaults.HostFiltering;

/// <summary>
/// Makes a web host refuse to start outside Development while its host filter accepts every <c>Host</c> header:
/// <code>
/// builder.RequireExplicitAllowedHosts();
/// </code>
/// </summary>
/// <remarks>
/// The check has no host-specific rule. A deployment either lists the host names in <see cref="AllowedHostsKey"/> or states in
/// <see cref="AllowAnyHostKey"/> that another component validates the header first.
/// </remarks>
[PublicAPI]
public static class ExplicitAllowedHostsExtensions
{
    /// <summary>The configuration key of the semicolon-separated host names the ASP.NET Core host filter accepts.</summary>
    public const string AllowedHostsKey = "AllowedHosts";

    /// <summary>The configuration key that, when <c>true</c>, accepts a host filter that allows every host.</summary>
    public const string AllowAnyHostKey = "Security:HostFiltering:AllowAnyHost";

    /// <summary>
    /// Validates the host filter at startup in every environment except Development. Startup fails when <see cref="AllowedHostsKey"/> is
    /// missing, empty or contains an entry that accepts every host, unless <see cref="AllowAnyHostKey"/> is <c>true</c>.
    /// </summary>
    /// <typeparam name="TBuilder">The host builder type.</typeparam>
    /// <param name="builder">The host builder.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    public static TBuilder RequireExplicitAllowedHosts<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (builder.Environment.IsDevelopment())
        {
            return builder;
        }

        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<HostFilteringOptions>, ExplicitAllowedHostsValidator>());
        builder.Services.AddOptions<HostFilteringOptions>().ValidateOnStart();

        return builder;
    }
}
