using SharedKernel.IntegrationTesting;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Admin.Api.Infrastructure.Documents;

/// <summary>
/// Runs the document scenarios on the isolated System stack, whose Admin API gives them a mutation rate-limit budget of their own:
/// the Admin API limits mutations per remote address, and every hosted test calls it from the loopback address.
/// </summary>
public sealed class DocumentApiFixture(HostedTestFixture shared) : ApiFixture(shared)
{
    protected override string Stack => HostedTestFixture.IsolatedSystemStack;

    protected override async Task<AspireTestApplication> GetApplication(CancellationToken ct) =>
        await Shared.GetApplication(HostedProfile.System, Stack, ct);
}
