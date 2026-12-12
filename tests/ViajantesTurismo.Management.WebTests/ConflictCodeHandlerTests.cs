using System.Net;
using System.Text;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Http;
using ViajantesTurismo.Management.Web.RepeatedCreates;
using ViajantesTurismo.Management.WebTests.Infrastructure;
using ViajantesTurismo.Resources;
using TestContext = Xunit.TestContext;

namespace ViajantesTurismo.Management.WebTests;

/// <summary>Covers how Management Web reads the problem code of a conflict and which clients do so.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class ConflictCodeHandlerTests
{
    [Theory]
    [InlineData("""{"status":409,"code":"already_created"}""", true)]
    [InlineData("""{"status":409,"code":"conflict"}""", false)]
    public async Task Every_client_of_the_host_tells_a_repeated_create_from_another_conflict(string problem, bool alreadyExisted)
    {
        // Arrange
        using var api = new RecordingHttpMessageHandler(_ => HttpResponseFactory.Json(problem, HttpStatusCode.Conflict));
        await using var host = new ProductionManagementWebTestHost("management.test", outbound: api);
        using var client = host.CreateOutboundClient(new Uri("https://api.test"));
        var sut = new ToursApiClient(client);

        // Act
        var outcome = await sut.CreateTour(BuildCreateTourDto(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.AlreadyExisted().ShouldBe(alreadyExisted);
        api.Requests.ShouldHaveCount(1);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "")]
    [InlineData(HttpStatusCode.Conflict, "not json")]
    [InlineData(HttpStatusCode.Conflict, "[]")]
    [InlineData(HttpStatusCode.Conflict, """{"status":409}""")]
    [InlineData(HttpStatusCode.Conflict, """{"code":7}""")]
    [InlineData(HttpStatusCode.BadRequest, """{"code":"already_created"}""")]
    public async Task An_answer_without_a_conflict_code_leaves_the_request_without_one(HttpStatusCode status, string body)
    {
        // Arrange
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("https://api.test/records"));
        using var invoker = ConflictCodeInvoker.Create(status, body);

        // Act
        using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(status);
        request.Options.TryGetValue(ApiProblemCodes.ConflictCode, out _).ShouldBeFalse();
    }

    [Fact]
    public async Task The_body_of_a_conflict_stays_readable()
    {
        // Arrange
        const string body = """{"code":"conflict","detail":"Taken."}""";
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("https://api.test/records"));
        using var invoker = ConflictCodeInvoker.Create(HttpStatusCode.Conflict, body);

        // Act
        using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);
        var read = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        read.ShouldBe(body);
        request.Options.TryGetValue(ApiProblemCodes.ConflictCode, out var code).ShouldBeTrue();
        code.ShouldBe("conflict");
    }

    [Fact]
    public async Task A_conflict_body_above_the_limit_fails_the_request()
    {
        // Arrange
        var body = new StringBuilder("""{"code":"conflict","detail":" """).Append('x', 100_000).Append("\"}").ToString();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("https://api.test/records"));
        using var invoker = ConflictCodeInvoker.Create(HttpStatusCode.Conflict, body);

        // Act
        Func<Task> send = async () => await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        await send.ShouldThrow<HttpRequestException>();
    }
}
