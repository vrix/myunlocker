$ErrorActionPreference = "Stop"

$project = Join-Path $PSScriptRoot "MyUnlocker\MyUnlocker.csproj"
$output = Join-Path $PSScriptRoot "artifacts\win-x64"
$executable = Join-Path $output "MyUnlocker.exe"
$archive = Join-Path $output "MyUnlocker.zip"
$version = (& dotnet msbuild $project -nologo -getProperty:Version).Trim()
if ($LASTEXITCODE -ne 0) { throw "Could not read the project version" }

dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o $output
if ($LASTEXITCODE -ne 0) { throw "Publish failed with exit code $LASTEXITCODE" }

$actualVersion = (Get-Item -LiteralPath $executable).VersionInfo.ProductVersion
if ($actualVersion -ne $version) {
    throw "Version mismatch: project=$version, executable=$actualVersion"
}

Compress-Archive -LiteralPath $executable -DestinationPath $archive -Force
Write-Host "Published: $executable (version $actualVersion)"
Write-Host "Archive: $archive"
