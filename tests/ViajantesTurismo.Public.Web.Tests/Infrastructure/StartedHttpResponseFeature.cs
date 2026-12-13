using Microsoft.AspNetCore.Http.Features;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>A response feature whose headers were already sent.</summary>
internal sealed class StartedHttpResponseFeature : HttpResponseFeature
{
    /// <inheritdoc />
    public override bool HasStarted => true;
}
