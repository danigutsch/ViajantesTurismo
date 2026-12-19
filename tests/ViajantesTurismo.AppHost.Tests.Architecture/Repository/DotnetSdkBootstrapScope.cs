using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using SharedKernel.Testing;
using ProcessorArchitecture = System.Runtime.InteropServices.Architecture;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

/// <summary>A temporary workspace with fake dotnet, curl and download metadata that runs the SDK bootstrap script (bash or PowerShell) against a pinned global.json.</summary>
internal sealed class DotnetSdkBootstrapScope : IDisposable
{
    private readonly TemporaryWorkspace _workspace = new();
    private readonly bool _powershell;
    private readonly string _repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
    private readonly PowerShellPlatform? _emulatedPlatform;
    private readonly string _rid;
    private readonly string _archiveName;

    /// <summary>
    /// Builds the workspace for the bash or PowerShell bootstrap script with a pinned SDK 10.0.303 archive and fake tools.
    /// An emulated platform makes the PowerShell script take that platform's branch and builds its kind of archive.
    /// </summary>
    public DotnetSdkBootstrapScope(bool powershell, PowerShellPlatform? emulatedPlatform = null)
    {
        _powershell = powershell;
        _emulatedPlatform = emulatedPlatform;
        var platform = emulatedPlatform ?? (OperatingSystem.IsMacOS() ? PowerShellPlatform.MacOS : PowerShellPlatform.Linux);
        _rid = $"{Moniker(platform)}-{ArchitectureMoniker()}";
        _archiveName = platform == PowerShellPlatform.Windows ? "sdk.zip" : "sdk.tar.gz";
        _workspace.WriteFile("global.json", "{\"sdk\":{\"version\":\"10.0.303\",\"rollForward\":\"disable\"}}");
        _workspace.WriteFile("sdks.txt", string.Empty);
        _workspace.WriteFile("payload/sdk/10.0.303/dotnet.dll", "fixture");
        _workspace.WriteFile("payload/dotnet", "new host");
        _workspace.WriteFile("install/dotnet", "existing host");
        _workspace.WriteFile("install/sdk/10.0.302/marker", "old sdk");
        _workspace.WriteFile("bin/dotnet", "#!/usr/bin/env bash\ncat \"$FAKE_DOTNET_SDKS_FILE\"\n");
        _workspace.WriteFile("bin/python3", "#!/usr/bin/env bash\necho 'SDK bootstrap must not invoke Python' >&2\nexit 99\n");
        _workspace.WriteFile("bin/curl", """
            #!/usr/bin/env bash
            set -euo pipefail
            output=""
            url=""
            while [[ $# -gt 0 ]]; do
                case "$1" in
                    --output) shift; output="$1" ;;
                    https://*) url="$1" ;;
                esac
                shift
            done
            printf '%s\n' "$url" >> "$FAKE_WEB_LOG"
            if [[ "${FAKE_WEB_FAIL:-}" == "true" ]]; then
                echo "curl: (22) The requested URL returned error: 403" >&2
                exit 22
            fi
            case "$url" in
                https://builds.dotnet.microsoft.com/dotnet/release-metadata/*) cp "$FAKE_METADATA_FILE" "$output" ;;
                https://builds.dotnet.microsoft.com/dotnet/Sdk/*) cp "$FAKE_ARCHIVE_FILE" "$output" ;;
                *) exit 65 ;;
            esac
            """);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(PathFor("bin/dotnet"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.SetUnixFileMode(PathFor("bin/python3"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.SetUnixFileMode(PathFor("bin/curl"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        _workspace.WriteFile("invoke.ps1", """
            $ErrorActionPreference = "Stop"
            function global:Invoke-WebRequest {
                param([uri]$Uri, [string]$OutFile, [switch]$UseBasicParsing)
                $null = $UseBasicParsing
                Add-Content -Path $env:FAKE_WEB_LOG -Value $Uri.AbsoluteUri
                if ($env:FAKE_WEB_FAIL -eq "true") { throw "403 (Forbidden)" }
                if ($Uri.Host -eq "builds.dotnet.microsoft.com" -and $Uri.AbsolutePath.StartsWith("/dotnet/release-metadata/")) {
                    Copy-Item $env:FAKE_METADATA_FILE $OutFile
                } elseif ($Uri.Host -eq "builds.dotnet.microsoft.com" -and $Uri.AbsolutePath.StartsWith("/dotnet/Sdk/")) {
                    Copy-Item $env:FAKE_ARCHIVE_FILE $OutFile
                } else { throw "Unexpected URI: $Uri" }
            }
            & $env:BOOTSTRAP_SUBJECT -GlobalJson $env:BOOTSTRAP_GLOBAL_JSON -InstallDir $env:BOOTSTRAP_INSTALL_DIR -Install:($env:BOOTSTRAP_INSTALL -eq "true")
            """);
        WriteArchive();
        WriteMetadata();
    }

    /// <summary>Returns the path inside the workspace.</summary>
    public string PathFor(string path) => Path.Combine(_workspace.RootPath, path);

    /// <summary>Reports whether the file exists in the workspace.</summary>
    public bool FileExists(string path) => _workspace.FileExists(path);

    /// <summary>Makes the fake dotnet report the version as the installed SDK.</summary>
    public void SetInstalledVersion(string version) =>
        _workspace.WriteFile("sdks.txt", $"{version} [{PathFor("install/sdk")}]\n");

    /// <summary>Writes alternate.json, which pins SDK 10.0.304.</summary>
    public void WriteAlternateGlobalJson() =>
        _workspace.WriteFile("alternate.json", "{\"sdk\":{\"version\":\"10.0.304\",\"rollForward\":\"disable\"}}");

    /// <summary>Replaces the SDK archive with content that is not an archive.</summary>
    public void CorruptArchive() => _workspace.WriteFile(_archiveName, "not an SDK archive");

    /// <summary>Adds a fake cp that rejects --update with an argument, as older coreutils do.</summary>
    public void UseCopyWithoutUpdateArgument()
    {
        _workspace.WriteFile("bin/cp", """
            #!/usr/bin/env bash
            if [[ "$1" == "--help" ]]; then
                printf '%s\n' '  -u, --update  copy only newer source files'
                exit 0
            fi
            for argument in "$@"; do
                case "$argument" in
                    --update=*) echo "cp: option '--update' does not allow an argument" >&2; exit 1 ;;
                esac
            done
            exec /bin/cp "$@"
            """);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(PathFor("bin/cp"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    /// <summary>Writes the release metadata for the archive, using an invalid hash when requested.</summary>
    public void WriteMetadata(bool invalidHash = false)
    {
        var hash = invalidHash ? new string('0', 128) : Convert.ToHexString(SHA512.HashData(File.ReadAllBytes(PathFor(_archiveName))));
        var metadata = new
        {
            releases = new[]
            {
                new
                {
                    sdks = new[]
                    {
                        new
                        {
                            version = "10.0.303",
                            files = new[]
                            {
                                new
                                {
                                    name = $"dotnet-{_archiveName.Replace("sdk", $"sdk-{_rid}", StringComparison.Ordinal)}",
                                    rid = _rid,
                                    url = $"https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.303/dotnet-{_archiveName.Replace("sdk", $"sdk-{_rid}", StringComparison.Ordinal)}",
                                    hash
                                }
                            }
                        }
                    }
                }
            }
        };
        _workspace.WriteFile("metadata.json", JsonSerializer.Serialize(metadata));
    }

    /// <summary>Runs the bootstrap script with the fake tools first on PATH, optionally installing or failing every download, and returns its process result.</summary>
    public async Task<TestProcessResult> Run(bool install, CancellationToken ct, string globalJson = "global.json", bool failDownloads = false)
    {
        var subject = Path.Combine(_repositoryRoot, "scripts", _powershell ? "ensure-dotnet-sdk.ps1" : "ensure-dotnet-sdk.sh");
        var environment = new Dictionary<string, string?>
        {
            ["PATH"] = $"{PathFor("bin")}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}",
            ["FAKE_DOTNET_SDKS_FILE"] = PathFor("sdks.txt"),
            ["FAKE_WEB_LOG"] = PathFor("web.log"),
            ["FAKE_METADATA_FILE"] = PathFor("metadata.json"),
            ["FAKE_ARCHIVE_FILE"] = PathFor(_archiveName),
            ["BOOTSTRAP_SUBJECT"] = subject,
            ["BOOTSTRAP_GLOBAL_JSON"] = PathFor(globalJson),
            ["BOOTSTRAP_INSTALL_DIR"] = PathFor("install"),
            ["BOOTSTRAP_INSTALL"] = install ? "true" : "false",
            ["FAKE_WEB_FAIL"] = failDownloads ? "true" : "false"
        };
        if (_powershell)
        {
            // WORKAROUND: the SDK that runs the tests exports DOTNET_ROOT_<ARCH> for its children. A framework-dependent pwsh, as in
            // the devcontainer image, then looks for its runtime in the pinned SDK directory instead of its own installation.
            // It can go once the test child processes no longer inherit the SDK's DOTNET_ROOT variables.
            foreach (var variable in Environment.GetEnvironmentVariables().Keys.Cast<string>()
                .Where(static name => name.StartsWith("DOTNET_ROOT", StringComparison.Ordinal)))
            {
                environment[variable] = null;
            }
        }

        List<string> arguments = (_powershell, _emulatedPlatform) switch
        {
            (true, { } platform) => [.. PowerShell.CreateScriptArguments(platform, PathFor("invoke.ps1"), [])],
            (true, null) => ["-NoLogo", "-NoProfile", "-File", PathFor("invoke.ps1")],
            _ => [subject, "--global-json", PathFor(globalJson), "--install-dir", PathFor("install")]
        };
        if (install && !_powershell)
        {
            arguments.Add("--install");
        }

        return await TestProcess.Run(_powershell ? PowerShell.Executable : "bash", _workspace.RootPath, arguments, ct, environment);
    }

    /// <summary>Deletes the workspace.</summary>
    public void Dispose() => _workspace.Dispose();

    private static string Moniker(PowerShellPlatform platform) => platform switch
    {
        PowerShellPlatform.Windows => "win",
        PowerShellPlatform.MacOS => "osx",
        PowerShellPlatform.Linux => "linux",
        _ => throw new ArgumentOutOfRangeException(nameof(platform), platform, "Unknown PowerShell platform.")
    };

    private static string ArchitectureMoniker() => RuntimeInformation.OSArchitecture switch
    {
        ProcessorArchitecture.X64 => "x64",
        ProcessorArchitecture.Arm64 => "arm64",
        ProcessorArchitecture.Arm => "arm",
        _ => throw new PlatformNotSupportedException("Unsupported SDK fixture architecture.")
    };

    private void WriteArchive()
    {
        if (_archiveName.EndsWith(".zip", StringComparison.Ordinal))
        {
            ZipFile.CreateFromDirectory(PathFor("payload"), PathFor(_archiveName));
            return;
        }

        using var archive = File.Create(PathFor(_archiveName));
        using var compressed = new GZipStream(archive, CompressionMode.Compress);
        TarFile.CreateFromDirectory(PathFor("payload"), compressed, includeBaseDirectory: false);
    }
}
