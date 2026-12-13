using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ViajantesTurismo.Public.Web.Branding;
using ViajantesTurismo.Public.Web.Components;

namespace ViajantesTurismo.Public.Web.Tests.Branding;

/// <summary>Stands in for the Catalog host that stores the brand logo.</summary>
internal static class PublicBrandLogoUpstream
{
    /// <summary>Creates a successful WebP answer with the given bytes.</summary>
    public static HttpResponseMessage WebP(byte[] bytes)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new("image/webp");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>Sends the logo requests of the hosted site to the given handler, through the real resilience pipeline.</summary>
    public static WebApplicationFactory<App> Use(WebApplicationFactory<App> root, HttpMessageHandler upstream) =>
        root.WithWebHostBuilder(builder => builder.ConfigureServices(services => services
            .AddHttpClient<PublicBrandLogoClient>(client => client.BaseAddress = new Uri("http://catalog.test"))
            .ConfigurePrimaryHttpMessageHandler(() => upstream)));
}
