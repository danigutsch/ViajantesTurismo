namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Assertions about a finished Production start of the public site.</summary>
internal static class StartupRunShouldExtensions
{
    /// <summary>The process failed because the sitemap canonical origin is not an absolute origin.</summary>
    public static void ShouldRefuseTheCanonicalOrigin(this (int ExitCode, string Output) run)
    {
        run.ExitCode.ShouldNotBe(0);
        run.Output.ShouldContain("OptionsValidationException", StringComparison.Ordinal);
        run.Output.ShouldContain(
            "Set PublicWeb:Sitemap:CanonicalOrigin to the site's absolute http or https origin without a path",
            StringComparison.Ordinal);
    }
}
