namespace ViajantesTurismo.Admin.Api.Tests.Api;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class AdminApiMutationAuthorizationTests
{
    [Fact]
    public async Task Admin_mutation_endpoints_reject_anonymous_requests()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();

        // Act
        foreach (var (method, path) in AdminMutationRoutes.Protected)
        {
            using var request = AdminApiMutationRequestFactory.Create(method, path);
            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task Admin_mutation_endpoints_reject_authenticated_callers_without_permissions()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClientAs("Guest");

        // Act
        foreach (var (method, path) in AdminMutationRoutes.Protected)
        {
            using var request = AdminApiMutationRequestFactory.Create(method, path);
            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }
}
