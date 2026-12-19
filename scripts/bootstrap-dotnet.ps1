#!/usr/bin/env pwsh
# Managed by sharedkernel-repo baseline (sha256 61026397c88d7d1e1eb4f23e87304bd61cac534fcb938d5524a880994d30ac6c); change the baseline configuration instead of editing this file.
#requires -Version 7.0

[CmdletBinding()]
param(
    [switch]$Install,
    [string]$GlobalJson,
    [string]$InstallDir,
    [switch]$Help
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Write-Usage {
    Write-Output @'
Usage: pwsh -NoProfile -File scripts/bootstrap-dotnet.ps1 [-Install] [-GlobalJson PATH] [-InstallDir PATH] [-Help]

Checks for the exact .NET SDK that global.json pins. Without -Install nothing is downloaded.
  -Install          download, verify and install the missing SDK side by side
  -GlobalJson PATH  read the pinned version from PATH instead of the repository global.json
  -InstallDir PATH  merge the SDK into the dotnet root PATH without replacing existing files;
                    by default the SDK is installed under bin/sharedkernel-dotnet/<version>/<rid>
  -Help             print this text
'@
}

function Stop-Bootstrap {
    param([Parameter(Mandatory)][string]$Message)
    [Console]::Error.WriteLine("bootstrap-dotnet: $Message")
    exit 1
}

function Get-Field {
    param($Object, [Parameter(Mandatory)][string]$Name)
    if ($null -eq $Object) {
        return $null
    }
    $property = $Object.PSObject.Properties[$Name]
    if ($null -eq $property) {
        return $null
    }
    return $property.Value
}

function Test-SdkListed {
    param([Parameter(Mandatory)][string]$Host_)
    try {
        $listed = @(& $Host_ --list-sdks 2> $null)
    }
    catch {
        return $false
    }
    if ($LASTEXITCODE -ne 0) {
        return $false
    }
    $pattern = '^' + [regex]::Escape($script:Sdk) + ' \['
    return $null -ne ($listed | Where-Object { "$_" -match $pattern } | Select-Object -First 1)
}

function Save-Download {
    param(
        [Parameter(Mandatory)][uri]$Uri,
        [Parameter(Mandatory)][string]$OutFile,
        [Parameter(Mandatory)][int]$TimeoutSeconds,
        [Parameter(Mandatory)][long]$MaximumBytes
    )
    try {
        Invoke-WebRequest -UseBasicParsing -Uri $Uri -OutFile $OutFile -MaximumRedirection 0 -TimeoutSec $TimeoutSeconds
    }
    catch {
        Stop-Bootstrap "failed to download $($Uri.AbsoluteUri) (host $($Uri.Host)); the SDK bootstrap needs outbound HTTPS to builds.dotnet.microsoft.com. $($_.Exception.Message)"
    }
    if ((Get-Item -Path $OutFile).Length -gt $MaximumBytes) {
        Remove-Item -Path $OutFile -Force
        Stop-Bootstrap "the download of $($Uri.AbsoluteUri) is larger than $MaximumBytes bytes"
    }
}

function Merge-DirectoryWithoutOverwrite {
    param(
        [Parameter(Mandatory)][string]$Source,
        [Parameter(Mandatory)][string]$Destination
    )
    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    foreach ($directory in Get-ChildItem -Path $Source -Directory -Recurse) {
        $relativePath = [System.IO.Path]::GetRelativePath($Source, $directory.FullName)
        New-Item -ItemType Directory -Path (Join-Path $Destination $relativePath) -Force | Out-Null
    }
    foreach ($file in Get-ChildItem -Path $Source -File -Recurse) {
        $relativePath = [System.IO.Path]::GetRelativePath($Source, $file.FullName)
        $targetPath = Join-Path $Destination $relativePath
        if (-not (Test-Path -Path $targetPath)) {
            Copy-Item -Path $file.FullName -Destination $targetPath
        }
    }
}

if ($Help) {
    Write-Usage
    exit 0
}

$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($GlobalJson)) {
    $GlobalJson = Join-Path $root 'global.json'
}
if (-not (Test-Path -Path $GlobalJson -PathType Leaf)) {
    Stop-Bootstrap "global.json not found: $GlobalJson"
}
try {
    $script:Sdk = Get-Field (Get-Field (Get-Content -Path $GlobalJson -Raw | ConvertFrom-Json) 'sdk') 'version'
}
catch {
    Stop-Bootstrap "unable to read sdk.version from ${GlobalJson}: $($_.Exception.Message)"
}
if ($script:Sdk -isnot [string] -or $script:Sdk -cnotmatch '\A[0-9]{1,2}\.[0-9]{1,3}\.[0-9]{1,4}(-[0-9A-Za-z]+(\.[0-9A-Za-z]+)*)?\z') {
    Stop-Bootstrap "$GlobalJson must specify an exact SDK version"
}
$sdk = $script:Sdk

if ($null -ne (Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue) -and (Test-SdkListed 'dotnet')) {
    Write-Output "SDK $sdk is already installed."
    exit 0
}
if (-not [string]::IsNullOrEmpty($InstallDir) -and (Test-Path -Path (Join-Path $InstallDir "sdk/$sdk/dotnet.dll") -PathType Leaf)) {
    Write-Output "SDK $sdk is already installed in $InstallDir."
    exit 0
}

if ($IsWindows) {
    $os = 'win'
    $extension = 'zip'
    $hostName = 'dotnet.exe'
}
elseif ($IsMacOS) {
    $os = 'osx'
    $extension = 'tar.gz'
    $hostName = 'dotnet'
}
elseif ($IsLinux) {
    $os = 'linux'
    $extension = 'tar.gz'
    $hostName = 'dotnet'
}
else {
    Stop-Bootstrap 'unsupported .NET SDK bootstrap operating system'
}
$architecture = switch ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture) {
    ([System.Runtime.InteropServices.Architecture]::X64) { 'x64'; break }
    ([System.Runtime.InteropServices.Architecture]::X86) { 'x86'; break }
    ([System.Runtime.InteropServices.Architecture]::Arm64) { 'arm64'; break }
    ([System.Runtime.InteropServices.Architecture]::Arm) { 'arm'; break }
    default { Stop-Bootstrap 'unsupported .NET SDK bootstrap architecture' }
}
$rid = "$os-$architecture"
$parent = Join-Path $root "bin/sharedkernel-dotnet/$sdk"
$target = Join-Path $parent $rid
if ([string]::IsNullOrEmpty($InstallDir) -and (Test-Path -Path (Join-Path $target $hostName) -PathType Leaf) -and (Test-SdkListed (Join-Path $target $hostName))) {
    Write-Output "SDK $sdk is already installed at $target."
    exit 0
}
if (-not $Install) {
    [Console]::Error.WriteLine("bootstrap-dotnet: SDK $sdk is required by $GlobalJson but is not installed.")
    Stop-Bootstrap 'To install it side by side without removing other SDKs, run again with -Install.'
}

$lockStream = $null
$lockPath = "$target.lock"
$scratch = $null
try {
    if ([string]::IsNullOrEmpty($InstallDir)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
        try {
            $lockStream = [System.IO.File]::Open($lockPath, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
        }
        catch {
            Stop-Bootstrap 'could not reserve the SDK installation directory'
        }
        if (Test-Path -Path $target) {
            Stop-Bootstrap 'the existing SDK installation directory is occupied'
        }
        $scratch = Join-Path $parent (".sdk." + [guid]::NewGuid().ToString('N'))
    }
    else {
        New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
        $scratch = Join-Path ([System.IO.Path]::GetTempPath()) ('bootstrap-dotnet-' + [guid]::NewGuid().ToString('N'))
    }
    New-Item -ItemType Directory -Path $scratch | Out-Null

    $base = 'https://builds.dotnet.microsoft.com/dotnet'
    $channel = ($sdk.Split('.')[0..1]) -join '.'
    $metadataPath = Join-Path $scratch 'releases.json'
    Save-Download -Uri "$base/release-metadata/$channel/releases.json" -OutFile $metadataPath -TimeoutSeconds 60 -MaximumBytes 16777216

    $candidates = [System.Collections.Generic.List[object]]::new()
    try {
        $metadata = Get-Content -Path $metadataPath -Raw | ConvertFrom-Json
        foreach ($release in @(Get-Field $metadata 'releases')) {
            foreach ($collection in 'sdks', 'sdk') {
                foreach ($entry in @(Get-Field $release $collection)) {
                    if ((Get-Field $entry 'version') -cne $sdk) {
                        continue
                    }
                    foreach ($file in @(Get-Field $entry 'files')) {
                        if ((Get-Field $file 'rid') -ceq $rid -and (Get-Field $file 'name') -ceq "dotnet-sdk-$rid.$extension") {
                            $candidates.Add([pscustomobject]@{ Url = [string](Get-Field $file 'url'); Hash = [string](Get-Field $file 'hash') })
                        }
                    }
                }
            }
        }
    }
    catch {
        $candidates.Clear()
    }
    $unique = @($candidates | Sort-Object -Property Url, Hash -Unique)
    if ($unique.Count -ne 1) {
        Stop-Bootstrap "official release metadata has no unique $sdk SDK archive for $rid"
    }

    $expectedUrl = "$base/Sdk/$sdk/dotnet-sdk-$sdk-$rid.$extension"
    if ($unique[0].Url -cne $expectedUrl) {
        Stop-Bootstrap 'Unexpected SDK download URL'
    }
    $expectedHash = $unique[0].Hash
    if ($expectedHash -cnotmatch '\A[0-9a-fA-F]{128}\z') {
        Stop-Bootstrap 'release metadata has no valid SHA-512 checksum'
    }

    $archivePath = Join-Path $scratch "sdk.$extension"
    Save-Download -Uri $expectedUrl -OutFile $archivePath -TimeoutSeconds 1200 -MaximumBytes 2147483648
    if ((Get-FileHash -Path $archivePath -Algorithm SHA512).Hash -ine $expectedHash) {
        Stop-Bootstrap "SHA-512 verification failed for .NET SDK $sdk"
    }

    $payload = Join-Path $scratch 'extracted'
    New-Item -ItemType Directory -Path $payload | Out-Null
    if ($extension -eq 'zip') {
        try {
            Expand-Archive -Path $archivePath -DestinationPath $payload
        }
        catch {
            Stop-Bootstrap 'Failed to extract the verified .NET SDK archive'
        }
    }
    else {
        & tar -xzf $archivePath -C $payload
        if ($LASTEXITCODE -ne 0) {
            Stop-Bootstrap 'Failed to extract the verified .NET SDK archive'
        }
    }
    $payloadHost = Join-Path $payload $hostName
    if (-not (Test-Path -Path (Join-Path $payload "sdk/$sdk/dotnet.dll") -PathType Leaf) -or -not (Test-SdkListed $payloadHost)) {
        Stop-Bootstrap "the verified archive does not contain .NET SDK $sdk"
    }

    if ([string]::IsNullOrEmpty($InstallDir)) {
        Move-Item -Path $payload -Destination $target
        Write-Output "Installed SDK $sdk at $target."
        exit 0
    }
    Merge-DirectoryWithoutOverwrite -Source $payload -Destination $InstallDir
    if (-not (Test-Path -Path (Join-Path $InstallDir "sdk/$sdk/dotnet.dll") -PathType Leaf)) {
        Stop-Bootstrap "failed to install .NET SDK $sdk"
    }
    Write-Output "Installed SDK $sdk side by side in $InstallDir."
    exit 0
}
finally {
    if ($null -ne $lockStream) {
        $lockStream.Dispose()
        Remove-Item -Path $lockPath -Force -ErrorAction SilentlyContinue
    }
    if ($null -ne $scratch) {
        Remove-Item -Path $scratch -Recurse -Force -ErrorAction SilentlyContinue
    }
}
