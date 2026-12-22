using Microsoft.AspNetCore.Builder;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure;

/// <summary>Hosts the Admin endpoints below an explicit URL path prefix.</summary>
internal sealed class AdminHypermediaPathBase : IStartupFilter
{
    /// <summary>The prefix used to mount the test API.</summary>
    internal const string Prefix = "/admin-proxy";

    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.UsePathBase(Prefix);
        next(app);
    };
}
