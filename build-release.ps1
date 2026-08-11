param(
    [string]$MySignToolCli = $env:MYSIGNTOOL_CLI,
    [string]$SigningProject = $env:MYSIGNTOOL_PROJECT,
    [string]$MakeNsis = $env:MAKENSIS_EXE
)

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "MyUnlocker\MyUnlocker.csproj"
$publishDirectory = Join-Path $PSScriptRoot "artifacts\win-x64"
$installerDirectory = Join-Path $PSScriptRoot "artifacts\installer"
$executable = Join-Path $publishDirectory "MyUnlocker.exe"
$archive = Join-Path $publishDirectory "MyUnlocker.zip"
$installerScript = Join-Path $PSScriptRoot "installer\MyUnlocker.nsi"
$icon = Join-Path $PSScriptRoot "MyUnlocker\myunlocker.ico"

if (-not $MySignToolCli) {
    $command = Get-Command "mysigntool-cli.cmd" -ErrorAction SilentlyContinue
    if ($command) { $MySignToolCli = $command.Source }
    else { $MySignToolCli = Join-Path (Split-Path $PSScriptRoot) "signtoolgui\build\windows\x64\runner\Release\mysigntool-cli.cmd" }
}
if (-not $SigningProject) { $SigningProject = $publishDirectory }
if (-not $MakeNsis) { $MakeNsis = "C:\Program Files (x86)\NSIS\makensis.exe" }

foreach ($required in @($MySignToolCli, $MakeNsis, $installerScript, $icon)) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) { throw "Required file not found: $required" }
}

$version = (& dotnet msbuild $project -nologo -getProperty:Version).Trim()
if ($LASTEXITCODE -ne 0) { throw "Could not read the project version" }
$branch = (& git -C $PSScriptRoot branch --show-current).Trim()
$commit = (& git -C $PSScriptRoot rev-parse --short=8 HEAD).Trim()
if ($branch -ne "V$version") { throw "Branch/version mismatch: branch=$branch, version=$version" }
if (& git -C $PSScriptRoot status --porcelain) { throw "Commit all source changes before publishing" }

$configuredProjects = (& $MySignToolCli list --json | ConvertFrom-Json).projects
if ($LASTEXITCODE -ne 0) { throw "Could not read MySignTool project configuration" }
$signingConfiguration = $configuredProjects | Where-Object { $_.path -ieq $SigningProject } | Select-Object -First 1
if (-not $signingConfiguration) { throw "Configure this generic directory in MySignTool first: $SigningProject" }
if (-not $signingConfiguration.ready) { throw "MySignTool project is not ready: $SigningProject" }

$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$installerName = "MyUnlocker-Setup-V$version-$timestamp-$commit.exe"
$installer = Join-Path $installerDirectory $installerName
New-Item -ItemType Directory -Path $publishDirectory, $installerDirectory -Force | Out-Null

dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o $publishDirectory
if ($LASTEXITCODE -ne 0) { throw "Publish failed with exit code $LASTEXITCODE" }
$actualVersion = (Get-Item -LiteralPath $executable).VersionInfo.ProductVersion
if ($actualVersion -ne $version) { throw "Version mismatch: project=$version, executable=$actualVersion" }

& $MySignToolCli sign-file --project $SigningProject --file $executable
if ($LASTEXITCODE -ne 0) { throw "MySignTool failed to sign the application" }
$signature = Get-AuthenticodeSignature -LiteralPath $executable
if (-not $signature.SignerCertificate -or $signature.Status -eq "NotSigned") { throw "Application signature verification failed" }

Compress-Archive -LiteralPath $executable -DestinationPath $archive -Force
& $MakeNsis "/DAPP_VERSION=$version" "/DAPP_EXE=$executable" "/DAPP_ICON=$icon" "/DOUTPUT_FILE=$installer" $installerScript
if ($LASTEXITCODE -ne 0) { throw "NSIS failed with exit code $LASTEXITCODE" }

& $MySignToolCli sign-file --project $SigningProject --file $installer
if ($LASTEXITCODE -ne 0) { throw "MySignTool failed to sign the installer" }
$installerSignature = Get-AuthenticodeSignature -LiteralPath $installer
if (-not $installerSignature.SignerCertificate -or $installerSignature.Status -eq "NotSigned") { throw "Installer signature verification failed" }

Write-Host "Application: $executable"
Write-Host "Archive: $archive"
Write-Host "Installer: $installer"
Write-Host "Version: $version"
Write-Host "Commit: $commit"
