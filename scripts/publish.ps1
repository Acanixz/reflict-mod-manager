<#
.SYNOPSIS
    Builds the Reflict release package.

.DESCRIPTION
    Publishes a self-contained, single-file, compressed win-x64 executable (no .NET install needed
    on the target machine), zips it together with the license and writes a SHA-256 checksum.

    The version comes from <Version> in reflict-mod-manager.csproj. Output goes to
    publish/<version>/ at the repository root, which is ignored by git:

        publish/<version>/bin/                            loose files, including the .pdb
        publish/<version>/Reflict-<version>-win-x64.zip   reflict-mod-manager.exe + LICENSE.txt
        publish/<version>/Reflict-<version>-win-x64.zip.sha256

    Works on Windows PowerShell 5.1 and PowerShell 7. Run from anywhere:
        powershell -ExecutionPolicy Bypass -File scripts/publish.ps1
#>
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'reflict-mod-manager\reflict-mod-manager.csproj'

$version = (& dotnet msbuild $project -getProperty:Version | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or -not $version) {
    throw 'Could not read <Version> from reflict-mod-manager.csproj.'
}

$outRoot = Join-Path $repoRoot "publish\$version"
$binDir = Join-Path $outRoot 'bin'

# Start clean, so files from an earlier run of the same version never end up in the zip
if (Test-Path $outRoot) {
    Remove-Item $outRoot -Recurse -Force
}

Write-Host "Publishing Reflict $version (Release, win-x64, self-contained)..."
& dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:GenerateFullPaths=true `
    -o $binDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed (exit code $LASTEXITCODE)."
}

$exePath = Join-Path $binDir 'reflict-mod-manager.exe'
$licensePath = Join-Path $binDir 'LICENSE.txt'
Copy-Item (Join-Path $repoRoot 'LICENSE') $licensePath

$zipName = "Reflict-$version-win-x64.zip"
$zipPath = Join-Path $outRoot $zipName
Compress-Archive -Path $exePath, $licensePath -DestinationPath $zipPath -CompressionLevel Optimal

$hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $zipName" | Out-File -FilePath "$zipPath.sha256" -Encoding ascii

Write-Host ''
Write-Host "Package: $zipPath"
Write-Host "SHA-256: $hash"
