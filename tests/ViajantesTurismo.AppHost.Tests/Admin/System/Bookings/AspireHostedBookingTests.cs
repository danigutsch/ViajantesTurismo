using SharedKernel.Testing;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Bases;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Fixtures;
using System.Text.RegularExpressions;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.Bookings;

[TestScope(TestScope.System)]
public class AspireHostedBookingTests(AspireSystemTestFixture fixture) : AspireSystemTestBase<AspireSystemTestFixture>(fixture)
{
    [Fact]
    public async Task AppHost_managed_fixture_exposes_loopback_endpoints_and_loads_the_web_app()
    {
        // Act
        await NavigateTo("/");

        // Assert
        ApiBaseUri.IsLoopback.ShouldBeTrue();
        ApiBaseUri.Port.ShouldBeGreaterThan(0);
        Fixture.WebAppUrl.IsLoopback.ShouldBeTrue();
        Fixture.WebAppUrl.Port.ShouldBeGreaterThan(0);
        await Expect(Page).ToHaveURLAsync(new Regex("/$"));
    }
}
