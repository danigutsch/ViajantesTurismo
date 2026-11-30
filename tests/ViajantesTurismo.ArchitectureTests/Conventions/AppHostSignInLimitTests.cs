using SharedKernel.IntegrationTesting;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.ArchitectureTests.Conventions;

/// <summary>Guards how the AppHost passes a sign-in limit to Management Web: only when its configuration names one.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestTraits.AppHostArea)]
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed class AppHostSignInLimitTests
{
    private const string AppHostKey = "AppHost:ManagementWeb:SignInPermitsPerMinute";
    private const string ManagementWebVariable = "Security__RateLimiting__SignIn__PermitsPerMinute";

    [Fact]
    public async Task Management_web_receives_the_sign_in_limit_named_by_the_orchestration_configuration()
    {
        // Arrange
        var builder = AppHostTestBuilder.Create(new Dictionary<string, string?> { [AppHostKey] = "600" });

        // Act
        AppHost.AppHostComposition.AddProductResources(builder, HostedProfile.System);
        var web = AppHostTestBuilder.Project(builder, ResourceNames.WebApp);
        var variables = await AppHostModel.EvaluateEnvironment(web, TestContext.Current.CancellationToken);

        // Assert
        variables[ManagementWebVariable].ShouldBe("600");
    }

    [Fact]
    public async Task Management_web_keeps_its_default_sign_in_limit_when_the_orchestration_configuration_names_none()
    {
        // Arrange
        var builder = AppHostTestBuilder.Create();

        // Act
        AppHost.AppHostComposition.AddProductResources(builder, HostedProfile.System);
        var web = AppHostTestBuilder.Project(builder, ResourceNames.WebApp);
        var variables = await AppHostModel.EvaluateEnvironment(web, TestContext.Current.CancellationToken);

        // Assert
        variables.Keys.ShouldNotContain(ManagementWebVariable);
    }
}
