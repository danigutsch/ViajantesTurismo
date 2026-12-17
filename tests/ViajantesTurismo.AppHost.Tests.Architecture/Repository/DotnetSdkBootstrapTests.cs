using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
[Collection("Repo config tool environment")]
public sealed class DotnetSdkBootstrapTests
{
    [UnixTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Installed_exact_sdk_requires_no_network(bool powershell)
    {
        // Arrange
        using var scope = new DotnetSdkBootstrapScope(powershell);
        scope.SetInstalledVersion("10.0.303");

        // Act
        var result = await scope.Run(install: false, TestContext.Current.CancellationToken);

        // Assert
        result.ExitCode.ShouldBe(0);
        result.StandardOutput.ShouldContain("10.0.303 is already installed", StringComparison.Ordinal);
        scope.FileExists("web.log").ShouldBeFalse();
    }

    [UnixTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Missing_sdk_requires_explicit_install_opt_in(bool powershell)
    {
        // Arrange
        using var scope = new DotnetSdkBootstrapScope(powershell);

        // Act
        var result = await scope.Run(install: false, TestContext.Current.CancellationToken);

        // Assert
        result.ExitCode.ShouldNotBe(0);
        result.StandardError.ShouldContain(powershell ? "-Install" : "--install", StringComparison.Ordinal);
        scope.FileExists("web.log").ShouldBeFalse();
    }

    [UnixTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Verified_exact_sdk_install_preserves_existing_sdk(bool powershell)
    {
        // Arrange
        using var scope = new DotnetSdkBootstrapScope(powershell);

        // Act
        var result = await scope.Run(install: true, TestContext.Current.CancellationToken);

        // Assert
        result.ExitCode.ShouldBe(0);
        scope.FileExists("install/sdk/10.0.303/dotnet.dll").ShouldBeTrue();
        scope.FileExists("install/sdk/10.0.302/marker").ShouldBeTrue();
        var host = await File.ReadAllTextAsync(scope.PathFor("install/dotnet"), TestContext.Current.CancellationToken);
        host.ShouldBe("existing host");
        var requests = await File.ReadAllTextAsync(scope.PathFor("web.log"), TestContext.Current.CancellationToken);
        requests.ShouldContain("/Sdk/10.0.303/", StringComparison.Ordinal);
        requests.ShouldContain("https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json", StringComparison.Ordinal);
        requests.ShouldNotContain("blob.core.windows.net", StringComparison.Ordinal);
    }

    [UnixTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failed_download_names_the_host_and_URL_that_failed(bool powershell)
    {
        // Arrange
        using var scope = new DotnetSdkBootstrapScope(powershell);

        // Act
        var result = await scope.Run(install: true, TestContext.Current.CancellationToken, failDownloads: true);

        // Assert
        result.ExitCode.ShouldNotBe(0);
        result.StandardError.ShouldContain("https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json", StringComparison.Ordinal);
        result.StandardError.ShouldContain("builds.dotnet.microsoft.com", StringComparison.Ordinal);
        scope.FileExists("install/sdk/10.0.303/dotnet.dll").ShouldBeFalse();
    }

    [UnixFact]
    public async Task Verified_install_supports_copy_with_a_boolean_update_option()
    {
        // Arrange
        using var scope = new DotnetSdkBootstrapScope(powershell: false);
        scope.UseCopyWithoutUpdateArgument();

        // Act
        var result = await scope.Run(install: true, TestContext.Current.CancellationToken);

        // Assert
        result.ExitCode.ShouldBe(0);
        scope.FileExists("install/sdk/10.0.303/dotnet.dll").ShouldBeTrue();
        scope.FileExists("install/sdk/10.0.302/marker").ShouldBeTrue();
        var host = await File.ReadAllTextAsync(scope.PathFor("install/dotnet"), TestContext.Current.CancellationToken);
        host.ShouldBe("existing host");
    }

    [UnixTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Checksum_mismatch_never_installs_unverified_sdk(bool powershell)
    {
        // Arrange
        using var scope = new DotnetSdkBootstrapScope(powershell);
        scope.WriteMetadata(invalidHash: true);

        // Act
        var result = await scope.Run(install: true, TestContext.Current.CancellationToken);

        // Assert
        result.ExitCode.ShouldNotBe(0);
        result.StandardError.ShouldContain("SHA-512 verification failed", StringComparison.Ordinal);
        scope.FileExists("install/sdk/10.0.303/dotnet.dll").ShouldBeFalse();
    }

    [UnixTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invalid_verified_archive_never_installs_sdk(bool powershell)
    {
        // Arrange
        using var scope = new DotnetSdkBootstrapScope(powershell);
        scope.CorruptArchive();
        scope.WriteMetadata();

        // Act
        var result = await scope.Run(install: true, TestContext.Current.CancellationToken);

        // Assert
        result.ExitCode.ShouldNotBe(0);
        result.StandardError.ShouldContain("Failed to extract the verified .NET SDK archive", StringComparison.Ordinal);
        scope.FileExists("install/sdk/10.0.303/dotnet.dll").ShouldBeFalse();
    }

    [UnixTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Explicit_global_JSON_selects_its_exact_sdk_without_network(bool powershell)
    {
        // Arrange
        using var scope = new DotnetSdkBootstrapScope(powershell);
        scope.WriteAlternateGlobalJson();
        scope.SetInstalledVersion("10.0.304");

        // Act
        var result = await scope.Run(install: false, TestContext.Current.CancellationToken, "alternate.json");

        // Assert
        result.ExitCode.ShouldBe(0);
        result.StandardOutput.ShouldContain("10.0.304 is already installed", StringComparison.Ordinal);
        scope.FileExists("web.log").ShouldBeFalse();
    }

    [PowerShellTheory]
    [InlineData(PowerShellPlatform.Windows, "win", ".zip")]
    [InlineData(PowerShellPlatform.MacOS, "osx", ".tar.gz")]
    [InlineData(PowerShellPlatform.Linux, "linux", ".tar.gz")]
    public async Task PowerShell_install_downloads_and_unpacks_the_archive_of_the_platform(PowerShellPlatform platform, string os, string suffix)
    {
        // Arrange
        using var scope = new DotnetSdkBootstrapScope(powershell: true, platform);

        // Act
        var result = await scope.Run(install: true, TestContext.Current.CancellationToken);

        // Assert
        result.ExitCode.ShouldBe(0, result.StandardError);
        scope.FileExists("install/sdk/10.0.303/dotnet.dll").ShouldBeTrue();
        scope.FileExists("install/sdk/10.0.302/marker").ShouldBeTrue();
        var requests = await File.ReadAllTextAsync(scope.PathFor("web.log"), TestContext.Current.CancellationToken);
        requests.ShouldContain($"/Sdk/10.0.303/dotnet-sdk-{os}-", StringComparison.Ordinal);
        requests.ShouldContain(suffix, StringComparison.Ordinal);
    }

    [PowerShellTheory]
    [InlineData(PowerShellPlatform.Windows)]
    [InlineData(PowerShellPlatform.MacOS)]
    [InlineData(PowerShellPlatform.Linux)]
    public async Task PowerShell_install_rejects_a_corrupt_archive_of_the_platform(PowerShellPlatform platform)
    {
        // Arrange
        using var scope = new DotnetSdkBootstrapScope(powershell: true, platform);
        scope.CorruptArchive();
        scope.WriteMetadata();

        // Act
        var result = await scope.Run(install: true, TestContext.Current.CancellationToken);

        // Assert
        result.ExitCode.ShouldNotBe(0);
        result.StandardError.ShouldContain("Failed to extract the verified .NET SDK archive", StringComparison.Ordinal);
        scope.FileExists("install/sdk/10.0.303/dotnet.dll").ShouldBeFalse();
    }
}
