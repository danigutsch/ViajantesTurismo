using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.Retry;
using ViajantesTurismo.Public.Web.Catalog;

namespace ViajantesTurismo.Public.Web.Tests.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestScope(TestScope.Unit)]
public sealed class PublicCatalogResilienceTests
{
    [Theory]
    [InlineData("/api/v1/public/catalog/tours/browse/page", HttpStatusCode.TooManyRequests, false)]
    [InlineData("/api/v1/public/branding", HttpStatusCode.TooManyRequests, false)]
    [InlineData("/api/v1/public/branding", HttpStatusCode.ServiceUnavailable, true)]
    [InlineData("/api/v1/public/branding/logo/aaaa", HttpStatusCode.TooManyRequests, false)]
    [InlineData("/api/v1/public/other", HttpStatusCode.TooManyRequests, true)]
    [InlineData("/api/v1/public/catalog/tours/browse/page", HttpStatusCode.ServiceUnavailable, true)]
    public async Task Only_a_public_visitor_quota_answer_is_final(string path, HttpStatusCode status, bool retried)
    {
        // Arrange
        var options = new HttpStandardResilienceOptions();
        PublicCatalogClientServiceCollectionExtensions.ConfigureResilience(options);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri("https://catalog.test"), path));
        using var response = new HttpResponseMessage(status) { RequestMessage = request };
        var context = ResilienceContextPool.Shared.Get(TestContext.Current.CancellationToken);
        context.SetRequestMessage(request);

        // Act
        var handled = await options.Retry.ShouldHandle(new RetryPredicateArguments<HttpResponseMessage>(context, Outcome.FromResult(response), 0));
        ResilienceContextPool.Shared.Return(context);

        // Assert
        handled.ShouldBe(retried);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_quota_answer_to_a_request_without_an_absolute_address_is_still_retried(bool relative)
    {
        // Arrange
        var options = new HttpStandardResilienceOptions();
        PublicCatalogClientServiceCollectionExtensions.ConfigureResilience(options);
        using var request = new HttpRequestMessage
        {
            RequestUri = relative ? new Uri("/api/v1/public/catalog/tours/browse/page", UriKind.Relative) : null
        };
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests) { RequestMessage = request };
        var context = ResilienceContextPool.Shared.Get(TestContext.Current.CancellationToken);
        context.SetRequestMessage(request);

        // Act
        var handled = await options.Retry.ShouldHandle(new RetryPredicateArguments<HttpResponseMessage>(context, Outcome.FromResult(response), 0));
        ResilienceContextPool.Shared.Return(context);

        // Assert
        handled.ShouldBeTrue();
    }

    [Fact]
    public void Resilience_configuration_requires_options()
    {
        // Arrange
        Action configure = () => PublicCatalogClientServiceCollectionExtensions.ConfigureResilience(null!);

        // Act
        var exception = configure.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("options");
    }
}
